using System.Globalization;
using Matrimony.Application.Common;
using Matrimony.Application.Discovery;
using Matrimony.Application.Profiles;
using Matrimony.Application.Staff;
using Matrimony.Domain.Audit;
using Matrimony.Domain.Members;
using Matrimony.Domain.Messaging;
using Matrimony.Domain.Social;
using Matrimony.Domain.Subscriptions;
using Matrimony.Infrastructure.Discovery;
using Matrimony.Infrastructure.Identity;
using Matrimony.Infrastructure.Persistence;
using Matrimony.Infrastructure.Profiles;
using Matrimony.Infrastructure.Subscriptions;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Staff;

/// <summary>Staff view of members: search, full profile (no plan locks, no photo privacy), suspend and restore.</summary>
public sealed class DirectoryService(
    AppDbContext db, IProfileService profiles, PhotoService photos, PlanResolver plans, TimeProvider time) : IDirectoryService
{
    public async Task<DirectoryPage> SearchAsync(string? search, Gender? gender, Guid? casteId, Guid? planId, bool? active, bool? profileVisible,
        DateOnly? joinedFrom, DateOnly? joinedTo, int page, int pageSize, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var allPlans = await plans.PlansAsync(ct);
        var defaultId = allPlans.FirstOrDefault(p => p.IsDefault)?.Id;

        var q = from u in db.Users.AsNoTracking()
                join p in db.MemberProfiles.AsNoTracking() on u.Id equals p.UserId
                join s in db.MemberSubscriptions.AsNoTracking() on u.Id equals s.UserId into subs
                from s in subs.DefaultIfEmpty()
                select new { u, p, Sub = s };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            q = q.Where(x => EF.Functions.ILike(x.u.Email!, term) || EF.Functions.ILike(x.u.PhoneNumber!, term)
                || EF.Functions.ILike((x.p.FirstName ?? "") + " " + (x.p.LastName ?? ""), term));
        }
        if (gender is not null) q = q.Where(x => x.p.Gender == gender);
        if (casteId is not null) q = q.Where(x => x.p.CasteId == casteId);
        if (active is not null) q = q.Where(x => x.u.IsActive == active);
        if (joinedFrom is { } jf) { var start = new DateTimeOffset(jf.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); q = q.Where(x => x.u.CreatedAt >= start); }
        if (joinedTo is { } jt) { var end = new DateTimeOffset(jt.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); q = q.Where(x => x.u.CreatedAt < end); }
        if (planId is not null)
        {
            q = planId == defaultId
                ? q.Where(x => x.Sub == null || (x.Sub.ExpiresAt != null && x.Sub.ExpiresAt <= now))
                : q.Where(x => x.Sub != null && x.Sub.PlanId == planId && (x.Sub.ExpiresAt == null || x.Sub.ExpiresAt > now));
        }
        if (profileVisible is not null)
        {
            var wantVisible = profileVisible.Value;
            q = q.Where(x => (x.p.FirstName != null && x.p.LastName != null && x.p.DateOfBirth != null && x.p.Gender != null && x.p.MaritalStatus != null
                    && x.p.MotherTongueId != null && x.p.HeightCm != null && x.p.CasteId != null && x.p.Gothram != null && x.p.StarId != null && x.p.RasiId != null
                    && (x.p.SubCasteId != null || !db.MetadataOptions.Any(o => o.ParentId == x.p.CasteId && o.IsActive))) == wantVisible);
        }

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(x => x.u.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var casteIds = rows.Where(r => r.p.CasteId is not null).Select(r => r.p.CasteId!.Value).Distinct().ToList();
        var castes = await db.MetadataOptions.AsNoTracking().Where(o => casteIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Name, ct);
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var items = new List<DirectoryItem>(rows.Count);
        foreach (var r in rows)
        {
            var activeSub = r.Sub is not null && (r.Sub.ExpiresAt is null || r.Sub.ExpiresAt > now);
            var plan = activeSub ? allPlans.FirstOrDefault(p => p.Id == r.Sub!.PlanId) : allPlans.FirstOrDefault(p => p.IsDefault);
            var name = $"{r.p.FirstName} {r.p.LastName}".Trim();
            var visible = r.p.BasicsCompleted && r.p.CasteId is not null && !string.IsNullOrWhiteSpace(r.p.Gothram) && r.p.StarId is not null && r.p.RasiId is not null
                && (r.p.SubCasteId is not null || !await db.MetadataOptions.AnyAsync(o => o.ParentId == r.p.CasteId && o.IsActive, ct));
            items.Add(new DirectoryItem(r.u.Id, name.Length == 0 ? "(no name yet)" : name, r.u.Email, r.u.PhoneNumber, r.p.Gender,
                r.p.DateOfBirth is { } dob ? Matching.Age(dob, today) : null,
                r.p.CasteId is { } c && castes.TryGetValue(c, out var cn) ? cn : null,
                plan?.Name ?? "—", r.u.IsActive, r.u.SuspendedAt is not null, visible, r.u.CreatedAt));
        }
        return new DirectoryPage(items, total, page, pageSize);
    }

    public async Task<DirectoryDetail> GetAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new AppException("not_found", "Member not found.", 404);
        var profile = await profiles.GetAsync(userId, ct);
        var effective = await plans.ForUserAsync(userId, ct);
        var photoMap = await photos.UrlsForAsync([userId], true, ct);

        var interests = await db.Interests.AsNoTracking().Where(i => i.SenderId == userId || i.ReceiverId == userId)
            .Select(i => new { i.SenderId, i.Status }).ToListAsync(ct);
        var summary = new InterestSummary(
            interests.Count(i => i.SenderId == userId), interests.Count(i => i.SenderId != userId), interests.Count(i => i.Status == InterestStatus.Accepted));

        var reports = await (from r in db.ProfileReports.AsNoTracking()
                             join p in db.MemberProfiles.AsNoTracking() on r.ReporterId equals p.UserId
                             where r.ReportedId == userId
                             orderby r.CreatedAt descending
                             select new { r.Id, p.FirstName, p.LastName, r.Reason, r.Details, r.Status, r.CreatedAt }).Take(50).ToListAsync(ct);
        var tickets = await db.SupportTickets.AsNoTracking().Where(t => t.UserId == userId).OrderByDescending(t => t.UpdatedAt).Take(20)
            .Select(t => new DirectoryTicketItem(t.Id, t.Subject, t.Category.ToString(), t.Status.ToString(), t.UpdatedAt)).ToListAsync(ct);

        return new DirectoryDetail(profile, user.Email, user.PhoneNumber, user.IsActive, user.SuspendedAt is not null, user.CreatedAt,
            effective.Name, effective.IsDefault ? null : effective.ExpiresAt,
            photoMap.GetValueOrDefault(userId) ?? [], summary,
            reports.Select(r => new DirectoryReportItem(r.Id, $"{r.FirstName} {r.LastName}".Trim(), r.Reason, r.Details, r.Status, r.CreatedAt)).ToList(), tickets);
    }

    public async Task SuspendAsync(Guid actorId, Guid userId, string? reason, CancellationToken ct)
    {
        var user = await RequireMemberAsync(userId, ct);
        var now = time.GetUtcNow();
        user.IsActive = false;
        user.SuspendedAt = now;
        await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.CreateVersion7(), ActorUserId = actorId, Action = "member.suspend", CreatedAt = now,
            Details = $"member {userId}{(string.IsNullOrWhiteSpace(reason) ? "" : ": " + reason.Trim())}",
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task ReactivateAsync(Guid actorId, Guid userId, CancellationToken ct)
    {
        var user = await RequireMemberAsync(userId, ct);
        user.IsActive = true;
        user.SuspendedAt = null;
        db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actorId, Action = "member.reactivate", Details = $"member {userId}", CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(ct);
    }

    private async Task<AppUser> RequireMemberAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new AppException("not_found", "Member not found.", 404);
        var isStaff = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                             where ur.UserId == userId && (r.Name == Roles.Admin || r.Name == Roles.Manager) select 1).AnyAsync(ct);
        if (isStaff || !await db.MemberProfiles.AnyAsync(p => p.UserId == userId, ct)) throw new AppException("invalid_target", "This action is for members only.");
        return user;
    }
}

public sealed class ReportService(AppDbContext db, TimeProvider time) : IReportService
{
    public async Task<IReadOnlyList<ReportListItem>> ListAsync(ReportStatus? status, CancellationToken ct)
    {
        var q = db.ProfileReports.AsNoTracking().AsQueryable();
        if (status is not null) q = q.Where(r => r.Status == status);
        var rows = await q.OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(ct);
        return await ToItemsAsync(rows, ct);
    }

    public async Task<ReportListItem> ReviewAsync(Guid actorId, Guid reportId, ReviewReportRequest request, CancellationToken ct)
    {
        if (request.Status is not (ReportStatus.Reviewed or ReportStatus.Dismissed))
            throw new AppException("invalid_status", "Choose Reviewed or Dismissed.");
        var r = await db.ProfileReports.FirstOrDefaultAsync(x => x.Id == reportId, ct) ?? throw new AppException("not_found", "Report not found.", 404);
        var now = time.GetUtcNow();
        r.Status = request.Status;
        r.ReviewedById = actorId;
        r.ReviewedAt = now;
        r.StaffNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actorId, Action = "report.review", CreatedAt = now, Details = $"report {r.Id} on {r.ReportedId}: {request.Status}" });

        if (request.SuspendReported)
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == r.ReportedId, ct);
            if (user is not null && await db.MemberProfiles.AnyAsync(p => p.UserId == user.Id, ct))
            {
                user.IsActive = false;
                user.SuspendedAt = now;
                await db.RefreshTokens.Where(t => t.UserId == user.Id && t.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
                db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actorId, Action = "member.suspend", CreatedAt = now, Details = $"member {user.Id}: from report {r.Id}" });
            }
        }
        await db.SaveChangesAsync(ct);
        return (await ToItemsAsync([r], ct))[0];
    }

    private async Task<IReadOnlyList<ReportListItem>> ToItemsAsync(IReadOnlyList<ProfileReport> rows, CancellationToken ct)
    {
        var ids = rows.SelectMany(r => new[] { r.ReporterId, r.ReportedId }).Distinct().ToList();
        var names = await db.MemberProfiles.AsNoTracking().Where(p => ids.Contains(p.UserId))
            .Select(p => new { p.UserId, p.FirstName, p.LastName }).ToDictionaryAsync(p => p.UserId, ct);
        string Name(Guid id) => names.TryGetValue(id, out var n) ? $"{n.FirstName} {n.LastName}".Trim() : "Member";

        var reportedIds = rows.Select(r => r.ReportedId).Distinct().ToList();
        var openCounts = await db.ProfileReports.AsNoTracking().Where(r => reportedIds.Contains(r.ReportedId) && r.Status == ReportStatus.Open)
            .GroupBy(r => r.ReportedId).Select(g => new { Id = g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.N, ct);

        return rows.Select(r => new ReportListItem(r.Id, r.ReporterId, Name(r.ReporterId), r.ReportedId, Name(r.ReportedId), r.Reason, r.Details, r.Status,
            r.CreatedAt, r.StaffNote, Math.Max(0, openCounts.GetValueOrDefault(r.ReportedId) - (r.Status == ReportStatus.Open ? 1 : 0)))).ToList();
    }
}

/// <summary>Builds the data for a biodata card. Contact details and date of birth are never included.</summary>
public sealed class BiodataService(AppDbContext db, IProfileService profiles, PhotoService photos, TimeProvider time) : IBiodataService
{
    public Task<BiodataResponse> ForMemberAsync(Guid userId, CancellationToken ct) => BuildAsync(userId, ct);

    public async Task<BiodataResponse> ForStaffAsync(Guid actorId, Guid memberId, CancellationToken ct)
    {
        if (!await db.MemberProfiles.AnyAsync(p => p.UserId == memberId, ct)) throw new AppException("not_found", "Member not found.", 404);
        var result = await BuildAsync(memberId, ct);
        db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actorId, Action = "biodata.download", Details = $"member {memberId}", CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(ct);
        return result;
    }

    private async Task<BiodataResponse> BuildAsync(Guid userId, CancellationToken ct)
    {
        var p = await profiles.GetAsync(userId, ct);
        var photo = (await photos.UrlsForAsync([userId], false, ct)).GetValueOrDefault(userId)?.FirstOrDefault();
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

        static string? Join(params string?[] parts)
        {
            var s = string.Join(", ", parts.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
            return s.Length == 0 ? null : s;
        }
        var marital = p.MaritalStatus switch
        {
            MaritalStatus.NeverMarried => "Never married", MaritalStatus.Divorced => "Divorced", MaritalStatus.Widowed => "Widowed", _ => null,
        };

        return new BiodataResponse(
            $"{p.FirstName} {p.LastName}".Trim(), p.Gender, p.DateOfBirth is { } dob ? Matching.Age(dob, today) : null,
            p.HeightCm is { } h ? $"{h} cm" : null, marital, p.MotherTongue?.Name, "Hindu", p.Caste?.Name, p.SubCaste?.Name, p.Gothram,
            p.Star?.Name, p.Rasi?.Name, p.TimeOfBirth?.ToString("h:mm tt", CultureInfo.InvariantCulture), p.Education?.Name,
            Join(p.OccupationType?.Name, p.Occupation?.Name), p.AnnualIncomeLakh is { } inc ? $"₹ {inc} LPA" : null,
            p.WorkCityText is not null ? Join(p.WorkCityText, p.WorkCountry?.Name) : Join(p.WorkTown?.Name ?? p.WorkCity?.Name ?? p.WorkState?.Name, p.WorkCountry?.Name),
            Join(p.NativeTown?.Name ?? p.NativeCity?.Name, p.NativeState?.Name), p.Diet?.Name, p.About, photo?.LargeUrl, time.GetUtcNow());
    }
}
