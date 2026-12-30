using Matrimony.Application.Common;
using Matrimony.Application.Support;
using Matrimony.Domain.Audit;
using Matrimony.Domain.Messaging;
using Matrimony.Domain.Security;
using Matrimony.Domain.Support;
using Matrimony.Infrastructure.Identity;
using Matrimony.Infrastructure.Persistence;
using Matrimony.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Support;

public sealed class SupportService(AppDbContext db, UserManager<AppUser> users, OtpService otp, TimeProvider time) : ISupportService
{
    private const int MaxOpenTickets = 5;
    private const int MaxNewPerDay = 10;

    // ---------- member ----------

    public async Task<IReadOnlyList<TicketListItem>> ListMineAsync(Guid userId, CancellationToken ct)
    {
        var rows = await db.SupportTickets.AsNoTracking().Where(t => t.UserId == userId).OrderByDescending(t => t.UpdatedAt).Take(100).ToListAsync(ct);
        return rows.Select(t => new TicketListItem(t.Id, t.Category, t.Subject, t.Status, t.CreatedAt, t.UpdatedAt, null, null, null)).ToList();
    }

    public async Task<TicketDetail> GetMineAsync(Guid userId, Guid ticketId, CancellationToken ct)
        => await DetailAsync(await OwnAsync(userId, ticketId, ct), includeInternal: false, ct);

    public async Task<TicketDetail> CreateAsync(Guid userId, CreateTicketRequest r, CancellationToken ct)
    {
        if (!Enum.IsDefined(r.Category)) throw new AppException("invalid_option", "Choose a category.");
        var now = time.GetUtcNow();
        if (await db.SupportTickets.CountAsync(t => t.UserId == userId && (t.Status == TicketStatus.Open || t.Status == TicketStatus.WaitingOnMember), ct) >= MaxOpenTickets)
            throw new AppException("too_many_open", "You already have several open requests. Please wait for a reply or close one first.", 409);
        if (await db.SupportTickets.CountAsync(t => t.UserId == userId && t.CreatedAt > now.AddDays(-1), ct) >= MaxNewPerDay)
            throw new AppException("ticket_limit", "You have sent many requests today. Please try again tomorrow.", 429);

        var t = new SupportTicket
        {
            Id = Guid.CreateVersion7(), UserId = userId, Category = r.Category, Subject = r.Subject.Trim(), CreatedAt = now, UpdatedAt = now,
        };

        if (r.Category == TicketCategory.PhoneChange)
        {
            var phone = PhoneNumbers.Normalize(r.NewPhone) ?? throw new AppException("invalid_phone", "Enter the new mobile number you want to use.");
            var me = await users.FindByIdAsync(userId.ToString());
            // A number that is not verified yet can be corrected by the member directly (Account page); support only handles verified ones.
            if (me is { PhoneNumberConfirmed: false })
                throw new AppException("use_phone_settings", "Your mobile number is not verified yet. You can correct and verify it yourself from your profile.", 409);
            if (me?.PhoneNumber == phone) throw new AppException("same_phone", "That is already your mobile number.");
            if (await db.VerifiedOwnerAsync(phone, ct) is not null) throw new AppException("phone_taken", "That mobile number is already used by another account.", 409);
            t.RequestedPhone = phone;
        }
        else if (r.Category == TicketCategory.DobChange)
        {
            var dob = r.NewDateOfBirth ?? throw new AppException("invalid_dob", "Enter the correct date of birth.");
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            if (dob > today.AddYears(-18)) throw new AppException("underage", "Members must be at least 18 years old.");
            if (dob < today.AddYears(-100)) throw new AppException("invalid_dob", "Enter a valid date of birth.");
            t.RequestedDob = dob;
        }

        db.SupportTickets.Add(t);
        db.TicketMessages.Add(new TicketMessage { Id = Guid.CreateVersion7(), TicketId = t.Id, AuthorId = userId, FromStaff = false, Body = r.Message.Trim(), CreatedAt = now });
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, false, ct);
    }

    public async Task<TicketDetail> ReplyAsync(Guid userId, Guid ticketId, TicketMessageRequest r, CancellationToken ct)
    {
        var t = await OwnAsync(userId, ticketId, ct);
        if (t.Status == TicketStatus.Closed) throw new AppException("ticket_closed", "This request is closed. Please raise a new one.", 409);
        var now = time.GetUtcNow();
        db.TicketMessages.Add(new TicketMessage { Id = Guid.CreateVersion7(), TicketId = t.Id, AuthorId = userId, FromStaff = false, Body = r.Body.Trim(), CreatedAt = now });
        t.Status = TicketStatus.Open; // a member reply reopens a resolved ticket
        t.ResolvedAt = null;
        t.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, false, ct);
    }

    public async Task<TicketDetail> CloseAsync(Guid userId, Guid ticketId, CancellationToken ct)
    {
        var t = await OwnAsync(userId, ticketId, ct);
        t.Status = TicketStatus.Closed;
        t.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, false, ct);
    }

    public async Task SendPhoneCodeAsync(Guid userId, Guid ticketId, CancellationToken ct)
    {
        var t = await OwnAsync(userId, ticketId, ct);
        RequireApprovedPhoneChange(t);
        await otp.SendAsync(userId, OtpPurpose.PhoneChange, OtpChannel.Sms, t.RequestedPhone!, ct);
    }

    public async Task<TicketDetail> VerifyPhoneAsync(Guid userId, Guid ticketId, VerifyPhoneRequest request, CancellationToken ct)
    {
        var t = await OwnAsync(userId, ticketId, ct);
        RequireApprovedPhoneChange(t);
        var phone = t.RequestedPhone!;
        await otp.VerifyAllAsync(userId, [new OtpCheck(OtpPurpose.PhoneChange, OtpChannel.Sms, phone, request.Code)], ct);

        var other = await db.VerifiedOwnerAsync(phone, ct);
        if (other is not null && other.Id != userId) throw new AppException("phone_taken", "That mobile number is now used by another account.", 409);
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new AppException("not_found", "Account not found.", 404);
        var old = user.PhoneNumber;
        user.PhoneNumber = phone;
        user.PhoneNumberConfirmed = true;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) throw new AppException("update_failed", result.Errors.First().Description);

        var now = time.GetUtcNow();
        t.Status = TicketStatus.Resolved;
        t.ResolvedAt = now;
        t.UpdatedAt = now;
        db.TicketMessages.Add(new TicketMessage { Id = Guid.CreateVersion7(), TicketId = t.Id, AuthorId = userId, FromStaff = false, Body = "I verified the new number. It is now my mobile number.", CreatedAt = now });
        db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = userId, Action = "member.phone_change", Details = $"ticket {t.Id}: {old} -> {phone}", CreatedAt = now });
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, false, ct);
    }

    private static void RequireApprovedPhoneChange(SupportTicket t)
    {
        if (t.Category != TicketCategory.PhoneChange || t.RequestedPhone is null) throw new AppException("invalid_ticket", "This request is not a mobile number change.");
        if (t.PhoneApprovedAt is null) throw new AppException("not_approved", "Our team has not approved this change yet.", 409);
        if (t.Status is TicketStatus.Resolved or TicketStatus.Closed) throw new AppException("ticket_closed", "This change is already completed.", 409);
    }

    // ---------- staff ----------

    public async Task<IReadOnlyList<TicketListItem>> QueueAsync(TicketStatus? status, TicketCategory? category, bool mineOnly, Guid staffId, CancellationToken ct)
    {
        var q = db.SupportTickets.AsNoTracking().AsQueryable();
        if (status is not null) q = q.Where(t => t.Status == status);
        if (category is not null) q = q.Where(t => t.Category == category);
        if (mineOnly) q = q.Where(t => t.AssignedToId == staffId);
        var rows = await q.OrderByDescending(t => t.UpdatedAt).Take(200).ToListAsync(ct);

        var names = await NamesAsync(rows.SelectMany(t => new[] { t.UserId, t.AssignedToId ?? Guid.Empty }).Distinct().ToList(), ct);
        return rows.Select(t => new TicketListItem(t.Id, t.Category, t.Subject, t.Status, t.CreatedAt, t.UpdatedAt,
            names.GetValueOrDefault(t.UserId), t.AssignedToId, t.AssignedToId is { } a ? names.GetValueOrDefault(a) : null)).ToList();
    }

    public async Task<TicketDetail> GetForStaffAsync(Guid ticketId, CancellationToken ct)
        => await DetailAsync(await AnyAsync(ticketId, ct), includeInternal: true, ct);

    public async Task<TicketDetail> StaffReplyAsync(Guid staffId, Guid ticketId, TicketMessageRequest r, CancellationToken ct)
    {
        var t = await AnyAsync(ticketId, ct);
        var now = time.GetUtcNow();
        db.TicketMessages.Add(new TicketMessage { Id = Guid.CreateVersion7(), TicketId = t.Id, AuthorId = staffId, FromStaff = true, IsInternal = r.Internal, Body = r.Body.Trim(), CreatedAt = now });
        if (!r.Internal)
        {
            if (t.Status is TicketStatus.Open or TicketStatus.WaitingOnMember) t.Status = TicketStatus.WaitingOnMember;
            await EmailAsync(t.UserId, $"Reply to your request: {t.Subject}", $"Our team replied to your request \"{t.Subject}\":\n\n{r.Body.Trim()}\n\nSign in and open Help & support to respond.", now, ct);
        }
        t.AssignedToId ??= staffId;
        t.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, true, ct);
    }

    public async Task<TicketDetail> SetStatusAsync(Guid staffId, Guid ticketId, TicketStatus status, CancellationToken ct)
    {
        if (!Enum.IsDefined(status)) throw new AppException("invalid_status", "Choose a valid status.");
        var t = await AnyAsync(ticketId, ct);
        var now = time.GetUtcNow();
        t.Status = status;
        t.ResolvedAt = status == TicketStatus.Resolved ? now : null;
        t.UpdatedAt = now;
        t.AssignedToId ??= staffId;
        if (status == TicketStatus.Resolved)
            await EmailAsync(t.UserId, $"Your request was resolved: {t.Subject}", $"Our team marked your request \"{t.Subject}\" as resolved. If something is still wrong, reply to it from Help & support.", now, ct);
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, true, ct);
    }

    public async Task<TicketDetail> AssignAsync(Guid staffId, Guid ticketId, Guid? assignee, CancellationToken ct)
    {
        var t = await AnyAsync(ticketId, ct);
        if (assignee is { } a)
        {
            var staff = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                               where ur.UserId == a && (r.Name == Roles.Admin || r.Name == Roles.Manager) select 1).AnyAsync(ct);
            if (!staff) throw new AppException("invalid_target", "Tickets can only be assigned to staff.");
        }
        t.AssignedToId = assignee;
        t.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, true, ct);
    }

    public async Task<TicketDetail> ApprovePhoneChangeAsync(Guid staffId, Guid ticketId, CancellationToken ct)
    {
        var t = await AnyAsync(ticketId, ct);
        if (t.Category != TicketCategory.PhoneChange || t.RequestedPhone is null) throw new AppException("invalid_ticket", "This ticket is not a mobile number change.");
        if (t.PhoneApprovedAt is not null) throw new AppException("already_approved", "This change is already approved.", 409);
        var other = await users.FindByNameAsync(t.RequestedPhone);
        if (other is not null) throw new AppException("phone_taken", "That mobile number is now used by another account.", 409);

        var now = time.GetUtcNow();
        t.PhoneApprovedAt = now;
        t.Status = TicketStatus.WaitingOnMember;
        t.AssignedToId ??= staffId;
        t.UpdatedAt = now;
        db.TicketMessages.Add(new TicketMessage
        {
            Id = Guid.CreateVersion7(), TicketId = t.Id, AuthorId = staffId, FromStaff = true, CreatedAt = now,
            Body = "We approved your request. Open this request and choose \"Send code\" to verify your new number. It becomes your sign-in number after you enter the code.",
        });
        db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = staffId, Action = "ticket.approve_phone", Details = $"ticket {t.Id}, member {t.UserId}, new number {t.RequestedPhone}", CreatedAt = now });
        await EmailAsync(t.UserId, "Your mobile number change was approved", "We approved your request. Sign in, open Help & support and verify the code sent to your new number.", now, ct);
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, true, ct);
    }

    public async Task<TicketDetail> ApplyDobChangeAsync(Guid staffId, Guid ticketId, CancellationToken ct)
    {
        var t = await AnyAsync(ticketId, ct);
        if (t.Category != TicketCategory.DobChange || t.RequestedDob is null) throw new AppException("invalid_ticket", "This ticket is not a date of birth change.");
        if (t.Status is TicketStatus.Resolved or TicketStatus.Closed) throw new AppException("ticket_closed", "This ticket is already completed.", 409);
        var profile = await db.MemberProfiles.FirstOrDefaultAsync(p => p.UserId == t.UserId, ct) ?? throw new AppException("not_found", "Profile not found.", 404);

        var now = time.GetUtcNow();
        var old = profile.DateOfBirth;
        profile.DateOfBirth = t.RequestedDob;
        profile.UpdatedAt = now;
        t.Status = TicketStatus.Resolved;
        t.ResolvedAt = now;
        t.AssignedToId ??= staffId;
        t.UpdatedAt = now;
        db.TicketMessages.Add(new TicketMessage
        {
            Id = Guid.CreateVersion7(), TicketId = t.Id, AuthorId = staffId, FromStaff = true, CreatedAt = now,
            Body = $"Your date of birth has been updated to {t.RequestedDob:d MMMM yyyy}.",
        });
        db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = staffId, Action = "member.dob_change", Details = $"ticket {t.Id}, member {t.UserId}: {old:yyyy-MM-dd} -> {t.RequestedDob:yyyy-MM-dd}", CreatedAt = now });
        await EmailAsync(t.UserId, "Your date of birth was updated", $"We updated your date of birth to {t.RequestedDob:d MMMM yyyy} as you asked.", now, ct);
        await db.SaveChangesAsync(ct);
        return await DetailAsync(t, true, ct);
    }

    // ---------- helpers ----------

    private async Task<SupportTicket> OwnAsync(Guid userId, Guid ticketId, CancellationToken ct)
        => await db.SupportTickets.FirstOrDefaultAsync(t => t.Id == ticketId && t.UserId == userId, ct) ?? throw new AppException("not_found", "Request not found.", 404);

    private async Task<SupportTicket> AnyAsync(Guid ticketId, CancellationToken ct)
        => await db.SupportTickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct) ?? throw new AppException("not_found", "Request not found.", 404);

    private async Task<Dictionary<Guid, string>> NamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var rows = await (from u in db.Users.AsNoTracking()
                          join p in db.MemberProfiles.AsNoTracking() on u.Id equals p.UserId into ps
                          from p in ps.DefaultIfEmpty()
                          where ids.Contains(u.Id)
                          select new { u.Id, u.Email, p.FirstName, p.LastName }).ToListAsync(ct);
        return rows.ToDictionary(x => x.Id, x => string.IsNullOrWhiteSpace(x.FirstName) ? (x.Email ?? "Staff") : $"{x.FirstName} {x.LastName}".Trim());
    }

    private async Task<TicketDetail> DetailAsync(SupportTicket t, bool includeInternal, CancellationToken ct)
    {
        var messages = await db.TicketMessages.AsNoTracking().Where(m => m.TicketId == t.Id && (includeInternal || !m.IsInternal))
            .OrderBy(m => m.CreatedAt).ToListAsync(ct);
        var ids = messages.Select(m => m.AuthorId).Append(t.UserId).Append(t.AssignedToId ?? Guid.Empty).Distinct().ToList();
        var names = await NamesAsync(ids, ct);
        var member = await db.Users.AsNoTracking().Where(u => u.Id == t.UserId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        var currentDob = await db.MemberProfiles.AsNoTracking().Where(p => p.UserId == t.UserId).Select(p => p.DateOfBirth).FirstOrDefaultAsync(ct);

        string Author(TicketMessage m) => m.FromStaff ? "Shubh Vivah support" : names.GetValueOrDefault(m.AuthorId, "Member");
        return new TicketDetail(t.Id, t.UserId, names.GetValueOrDefault(t.UserId, "Member"), includeInternal ? member : null, t.Category, t.Subject, t.Status,
            t.CreatedAt, t.UpdatedAt, t.RequestedPhone, t.PhoneApprovedAt is not null, t.RequestedDob, currentDob,
            t.AssignedToId, t.AssignedToId is { } a ? names.GetValueOrDefault(a) : null,
            messages.Select(m => new TicketMessageItem(m.Id, m.FromStaff, m.IsInternal, includeInternal && m.FromStaff ? names.GetValueOrDefault(m.AuthorId, "Staff") : Author(m), m.Body, m.CreatedAt)).ToList());
    }

    private async Task EmailAsync(Guid userId, string subject, string body, DateTimeOffset now, CancellationToken ct)
    {
        var email = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(email)) return;
        db.Outbox.Add(new OutboxMessage { Id = Guid.CreateVersion7(), Channel = OutboxChannel.Email, To = email, Subject = subject, Body = body, CreatedAt = now });
    }
}
