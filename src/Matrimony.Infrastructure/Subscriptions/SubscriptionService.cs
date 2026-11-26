using System.Security.Cryptography;
using Matrimony.Application.Common;
using Matrimony.Application.Subscriptions;
using Matrimony.Domain.Audit;
using Matrimony.Domain.Messaging;
using Matrimony.Domain.Subscriptions;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Matrimony.Infrastructure.Subscriptions;

/// <summary>Works out which plan applies to a member. Plans are cached briefly; admin edits clear the cache.</summary>
public sealed class PlanResolver(AppDbContext db, IMemoryCache cache, TimeProvider time) : IPlanResolver
{
    private const string CacheKey = "plans:all";

    public async Task<IReadOnlyList<Plan>> PlansAsync(CancellationToken ct)
        => (await cache.GetOrCreateAsync(CacheKey, async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return await db.Plans.AsNoTracking().OrderBy(p => p.DisplayOrder).ToListAsync(ct);
        }))!;

    public void Invalidate() => cache.Remove(CacheKey);

    public async Task<EffectivePlan> ForUserAsync(Guid userId, CancellationToken ct)
    {
        var plans = await PlansAsync(ct);
        var sub = await db.MemberSubscriptions.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
        var now = time.GetUtcNow();
        var active = sub is not null && (sub.ExpiresAt is null || sub.ExpiresAt > now) ? plans.FirstOrDefault(p => p.Id == sub.PlanId) : null;
        var plan = active ?? plans.FirstOrDefault(p => p.IsDefault);

        // No plans configured: fail closed (everything lockable is locked, no contact, no features).
        if (plan is null)
            return new EffectivePlan(Guid.Empty, "Basic", ProfileFields.All.Select(f => f.Key).ToHashSet(),
                PlanPhotoAccess.PrimaryOnly, PlanContactAccess.Never, new HashSet<string>(), null, true);

        return new EffectivePlan(plan.Id, plan.Name, plan.LockedFields.ToHashSet(), plan.PhotoAccess, plan.ContactAccess,
            plan.Features.ToHashSet(), active is null ? null : sub!.ExpiresAt, active is null || plan.IsDefault);
    }
}

public sealed class SubscriptionService(AppDbContext db, PlanResolver plans, TimeProvider time) : ISubscriptionService
{
    // ---------- member ----------

    public async Task<MySubscriptionResponse> GetMineAsync(Guid userId, CancellationToken ct)
    {
        var all = await plans.PlansAsync(ct);
        var effective = await plans.ForUserAsync(userId, ct);
        var current = all.FirstOrDefault(p => p.Id == effective.PlanId);
        var open = await db.UpgradeRequests.AsNoTracking()
            .Where(r => r.UserId == userId && r.Status == UpgradeRequestStatus.Open).OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(ct);

        return new MySubscriptionResponse(
            current is null ? FallbackSummary(effective) : ToSummary(current),
            effective.ExpiresAt,
            effective.IsDefault,
            all.Where(p => !p.IsHidden || p.Id == effective.PlanId).Select(ToSummary).ToList(),
            open is null ? null : (await ToItemsAsync([open], ct))[0],
            Catalog());
    }

    public async Task<UpgradeRequestItem> RequestUpgradeAsync(Guid userId, CreateUpgradeRequest request, CancellationToken ct)
    {
        var plan = (await plans.PlansAsync(ct)).FirstOrDefault(p => p.Id == request.PlanId && !p.IsHidden && !p.IsDefault)
            ?? throw new AppException("invalid_plan", "Choose a plan to upgrade to.");
        var effective = await plans.ForUserAsync(userId, ct);
        if (effective.PlanId == plan.Id && !effective.IsDefault)
            throw new AppException("already_on_plan", $"You are already on {plan.Name}.", 409);
        if (await db.UpgradeRequests.AnyAsync(r => r.UserId == userId && r.Status == UpgradeRequestStatus.Open, ct))
            throw new AppException("request_open", "You already have an upgrade request waiting. Our team will contact you soon.", 409);

        var r = new UpgradeRequest
        {
            Id = Guid.CreateVersion7(), UserId = userId, PlanId = plan.Id, CreatedAt = time.GetUtcNow(),
            Message = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim(),
        };
        db.UpgradeRequests.Add(r);
        await db.SaveChangesAsync(ct);
        return (await ToItemsAsync([r], ct))[0];
    }

    public async Task CancelRequestAsync(Guid userId, Guid requestId, CancellationToken ct)
    {
        var r = await db.UpgradeRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.UserId == userId, ct)
            ?? throw new AppException("not_found", "Request not found.", 404);
        if (r.Status != UpgradeRequestStatus.Open) throw new AppException("request_closed", "This request has already been handled.", 409);
        r.Status = UpgradeRequestStatus.Cancelled;
        r.HandledAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    // ---------- share link ----------

    public async Task<ShareLinkResponse?> GetShareLinkAsync(Guid userId, CancellationToken ct)
    {
        await RequireFeatureAsync(userId, ct);
        var link = await db.ShareLinks.AsNoTracking().Where(l => l.UserId == userId && l.RevokedAt == null)
            .OrderByDescending(l => l.CreatedAt).FirstOrDefaultAsync(ct);
        return link is null ? null : new ShareLinkResponse(link.Token, link.CreatedAt);
    }

    public async Task<ShareLinkResponse> CreateShareLinkAsync(Guid userId, CancellationToken ct)
    {
        await RequireFeatureAsync(userId, ct);
        var now = time.GetUtcNow();
        await db.ShareLinks.Where(l => l.UserId == userId && l.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(l => l.RevokedAt, now), ct);
        var link = new ShareLink
        {
            Id = Guid.CreateVersion7(), UserId = userId, CreatedAt = now,
            Token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_').TrimEnd('='),
        };
        db.ShareLinks.Add(link);
        await db.SaveChangesAsync(ct);
        return new ShareLinkResponse(link.Token, link.CreatedAt);
    }

    /// <summary>Revoking is always allowed, even after the feature is switched off for the member's plan.</summary>
    public async Task RevokeShareLinkAsync(Guid userId, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await db.ShareLinks.Where(l => l.UserId == userId && l.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(l => l.RevokedAt, now), ct);
    }

    private async Task RequireFeatureAsync(Guid userId, CancellationToken ct)
    {
        // A switched-off feature is hidden in the app; the API refuses it as if it did not exist.
        if (!(await plans.ForUserAsync(userId, ct)).Has(PlanFeatures.ShareProfileLink))
            throw new AppException("not_found", "Not found.", 404);
    }

    // ---------- admin: plans ----------

    public PlanCatalog Catalog() => new(
        ProfileFields.All.Select(f => new CatalogItem(f.Key, f.Label)).ToList(),
        PlanFeatures.All.Select(f => new CatalogItem(f.Key, f.Label)).ToList());

    public async Task<IReadOnlyList<PlanSummary>> ListPlansAsync(CancellationToken ct)
        => (await db.Plans.AsNoTracking().OrderBy(p => p.DisplayOrder).ToListAsync(ct)).Select(ToSummary).ToList();

    public async Task<PlanSummary> UpdatePlanAsync(Guid actorId, Guid planId, UpdatePlanRequest r, CancellationToken ct)
    {
        var unknownField = r.LockedFields.FirstOrDefault(k => !ProfileFields.IsKnown(k));
        if (unknownField is not null) throw new AppException("invalid_field", $"Unknown field '{unknownField}'.");
        var unknownFeature = r.Features.FirstOrDefault(k => !PlanFeatures.IsKnown(k));
        if (unknownFeature is not null) throw new AppException("invalid_feature", $"Unknown feature '{unknownFeature}'.");
        if (!Enum.IsDefined(r.PhotoAccess) || !Enum.IsDefined(r.ContactAccess)) throw new AppException("invalid_option", "Choose valid photo and contact options.");

        var plan = await db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct) ?? throw new AppException("not_found", "Plan not found.", 404);
        if (plan.IsDefault && r.IsHidden) throw new AppException("default_hidden", "The default plan cannot be hidden.");
        var name = r.Name.Trim();
        if (await db.Plans.AnyAsync(p => p.Id != planId && p.Name.ToLower() == name.ToLower(), ct))
            throw new AppException("duplicate", "Another plan already has this name.", 409);

        var before = Describe(plan);
        plan.Name = name;
        plan.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        plan.IsHidden = r.IsHidden;
        plan.DurationDays = r.DurationDays;
        plan.LockedFields = r.LockedFields.Distinct().ToList();
        plan.PhotoAccess = r.PhotoAccess;
        plan.ContactAccess = r.ContactAccess;
        plan.Features = r.Features.Distinct().ToList();
        plan.UpdatedAt = time.GetUtcNow();
        Audit(actorId, "plan.update", $"{plan.Code}: {before} -> {Describe(plan)}");
        await db.SaveChangesAsync(ct);
        plans.Invalidate();
        return ToSummary(plan);
    }

    public async Task MakeDefaultAsync(Guid actorId, Guid planId, CancellationToken ct)
    {
        var plan = await db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct) ?? throw new AppException("not_found", "Plan not found.", 404);
        if (plan.IsDefault) return;
        if (plan.IsHidden) throw new AppException("default_hidden", "A hidden plan cannot be the default. Show it first.");

        // Two steps inside one transaction: the unique index allows only one default at a time.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Plans.Where(p => p.IsDefault).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsDefault, false), ct);
        plan.IsDefault = true;
        plan.UpdatedAt = time.GetUtcNow();
        Audit(actorId, "plan.default", $"default plan -> {plan.Code}");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        plans.Invalidate();
    }

    // ---------- admin: members ----------

    public async Task<IReadOnlyList<AdminMemberItem>> SearchMembersAsync(string? search, CancellationToken ct)
    {
        var q = from u in db.Users.AsNoTracking()
                join p in db.MemberProfiles.AsNoTracking() on u.Id equals p.UserId
                join s in db.MemberSubscriptions.AsNoTracking() on u.Id equals s.UserId into subs
                from s in subs.DefaultIfEmpty()
                select new { u.Id, u.Email, u.PhoneNumber, u.IsActive, u.CreatedAt, p.FirstName, p.LastName, Sub = s };
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            q = q.Where(x => EF.Functions.ILike(x.Email!, term) || EF.Functions.ILike(x.PhoneNumber!, term)
                || EF.Functions.ILike((x.FirstName ?? "") + " " + (x.LastName ?? ""), term));
        }
        var rows = await q.OrderByDescending(x => x.CreatedAt).Take(30).ToListAsync(ct);
        var all = await plans.PlansAsync(ct);
        return rows.Select(x => ToMember(x.Id, $"{x.FirstName} {x.LastName}".Trim(), x.Email, x.PhoneNumber, x.IsActive, x.Sub, all)).ToList();
    }

    public async Task<AdminMemberItem> AssignPlanAsync(Guid actorId, Guid userId, AssignPlanRequest request, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new AppException("not_found", "Member not found.", 404);
        if (!await db.MemberProfiles.AnyAsync(p => p.UserId == userId, ct)) throw new AppException("not_member", "Plans apply to members only.");
        await AssignAsync(actorId, userId, request.PlanId, request.ExpiresAt, ct);
        await db.SaveChangesAsync(ct);

        var profile = await db.MemberProfiles.AsNoTracking().FirstAsync(p => p.UserId == userId, ct);
        var sub = await db.MemberSubscriptions.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
        return ToMember(userId, $"{profile.FirstName} {profile.LastName}".Trim(), user.Email, user.PhoneNumber, user.IsActive, sub, await plans.PlansAsync(ct));
    }

    /// <summary>Sets the member's plan (no save). The default plan removes the assignment; others need a future expiry or none.</summary>
    private async Task AssignAsync(Guid actorId, Guid userId, Guid planId, DateTimeOffset? expiresAt, CancellationToken ct)
    {
        var plan = (await plans.PlansAsync(ct)).FirstOrDefault(p => p.Id == planId) ?? throw new AppException("invalid_plan", "Choose a plan.");
        var now = time.GetUtcNow();
        if (expiresAt is not null && expiresAt <= now) throw new AppException("invalid_expiry", "The end date must be in the future.");

        var sub = await db.MemberSubscriptions.FirstOrDefaultAsync(s => s.UserId == userId, ct);
        if (plan.IsDefault)
        {
            if (sub is not null) db.MemberSubscriptions.Remove(sub);
            Audit(actorId, "subscription.assign", $"user {userId} -> {plan.Code} (default)");
        }
        else
        {
            if (sub is null)
            {
                sub = new MemberSubscription { UserId = userId };
                db.MemberSubscriptions.Add(sub);
            }
            sub.PlanId = plan.Id;
            sub.StartsAt = now;
            sub.ExpiresAt = expiresAt;
            sub.AssignedById = actorId;
            sub.ReminderSentAt = null;
            sub.ExpiryHandledAt = null;
            Audit(actorId, "subscription.assign", $"user {userId} -> {plan.Code} until {(expiresAt?.ToString("yyyy-MM-dd") ?? "changed")}");
        }

        await EmailAsync(userId, $"Your Shubh Vivah plan is now {plan.Name}",
            $"Your plan has been changed to {plan.Name}{(expiresAt is null || plan.IsDefault ? "" : $", valid until {expiresAt:d MMM yyyy}")}. Sign in to see what it includes.", ct);
    }

    // ---------- admin: upgrade requests ----------

    public async Task<IReadOnlyList<UpgradeRequestItem>> ListRequestsAsync(UpgradeRequestStatus? status, CancellationToken ct)
    {
        var q = db.UpgradeRequests.AsNoTracking();
        if (status is not null) q = q.Where(r => r.Status == status);
        return await ToItemsAsync(await q.OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(ct), ct);
    }

    public async Task<UpgradeRequestItem> ApproveAsync(Guid actorId, Guid requestId, HandleUpgradeRequest request, CancellationToken ct)
    {
        var r = await OpenRequestAsync(requestId, ct);
        var plan = (await plans.PlansAsync(ct)).First(p => p.Id == r.PlanId);
        var expires = request.ExpiresAt ?? (plan.DurationDays is { } d ? time.GetUtcNow().AddDays(d) : null);
        await AssignAsync(actorId, r.UserId, r.PlanId, expires, ct);
        Close(r, actorId, UpgradeRequestStatus.Approved, request.Note);
        await db.SaveChangesAsync(ct);
        return (await ToItemsAsync([r], ct))[0];
    }

    public async Task<UpgradeRequestItem> RejectAsync(Guid actorId, Guid requestId, HandleUpgradeRequest request, CancellationToken ct)
    {
        var r = await OpenRequestAsync(requestId, ct);
        Close(r, actorId, UpgradeRequestStatus.Rejected, request.Note);
        Audit(actorId, "upgrade.reject", $"request {r.Id} for user {r.UserId}");
        await EmailAsync(r.UserId, "About your Shubh Vivah upgrade request",
            "We could not complete your upgrade request this time." + (string.IsNullOrWhiteSpace(request.Note) ? "" : $" Note from our team: {request.Note.Trim()}"), ct);
        await db.SaveChangesAsync(ct);
        return (await ToItemsAsync([r], ct))[0];
    }

    private async Task<UpgradeRequest> OpenRequestAsync(Guid id, CancellationToken ct)
    {
        var r = await db.UpgradeRequests.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new AppException("not_found", "Request not found.", 404);
        if (r.Status != UpgradeRequestStatus.Open) throw new AppException("request_closed", "This request has already been handled.", 409);
        return r;
    }

    private void Close(UpgradeRequest r, Guid actorId, UpgradeRequestStatus status, string? note)
    {
        r.Status = status;
        r.HandledById = actorId;
        r.HandledAt = time.GetUtcNow();
        r.AdminNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    // ---------- helpers ----------

    private async Task<IReadOnlyList<UpgradeRequestItem>> ToItemsAsync(IReadOnlyList<UpgradeRequest> requests, CancellationToken ct)
    {
        var ids = requests.Select(r => r.UserId).Distinct().ToList();
        var people = await (from u in db.Users.AsNoTracking()
                            join p in db.MemberProfiles.AsNoTracking() on u.Id equals p.UserId
                            where ids.Contains(u.Id)
                            select new { u.Id, u.Email, p.FirstName, p.LastName }).ToDictionaryAsync(x => x.Id, ct);
        var all = await plans.PlansAsync(ct);
        var result = new List<UpgradeRequestItem>(requests.Count);
        foreach (var r in requests)
        {
            people.TryGetValue(r.UserId, out var who);
            var current = await plans.ForUserAsync(r.UserId, ct);
            result.Add(new UpgradeRequestItem(r.Id, r.UserId, who is null ? "Member" : $"{who.FirstName} {who.LastName}".Trim(), who?.Email,
                r.PlanId, all.FirstOrDefault(p => p.Id == r.PlanId)?.Name ?? "Plan", current.Name, r.Message, r.Status, r.CreatedAt, r.HandledAt, r.AdminNote));
        }
        return result;
    }

    private AdminMemberItem ToMember(Guid id, string name, string? email, string? phone, bool active, MemberSubscription? sub, IReadOnlyList<Plan> all)
    {
        var now = time.GetUtcNow();
        var expired = sub?.ExpiresAt is { } e && e <= now;
        var plan = sub is not null && !expired ? all.FirstOrDefault(p => p.Id == sub.PlanId) : all.FirstOrDefault(p => p.IsDefault);
        return new AdminMemberItem(id, name.Length == 0 ? "(no name yet)" : name, email, phone, active, sub?.PlanId, plan?.Name ?? "—", sub?.ExpiresAt, expired);
    }

    private static PlanSummary ToSummary(Plan p) => new(p.Id, p.Name, p.Description, p.DisplayOrder, p.IsHidden, p.IsDefault, p.DurationDays,
        p.LockedFields, p.PhotoAccess, p.ContactAccess, p.Features);

    private static PlanSummary FallbackSummary(EffectivePlan e) => new(e.PlanId, e.Name, null, 0, false, true, null,
        e.LockedFields.ToList(), e.PhotoAccess, e.ContactAccess, e.Features.ToList());

    private static string Describe(Plan p)
        => $"[{p.Name}; hidden={p.IsHidden}; days={p.DurationDays}; locked={string.Join(",", p.LockedFields)}; photos={p.PhotoAccess}; contact={p.ContactAccess}; features={string.Join(",", p.Features)}]";

    private void Audit(Guid actor, string action, string details)
        => db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actor, Action = action, Details = details.Length > 1000 ? details[..1000] : details, CreatedAt = time.GetUtcNow() });

    private async Task EmailAsync(Guid userId, string subject, string body, CancellationToken ct)
    {
        var email = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(email)) return;
        db.Outbox.Add(new OutboxMessage { Id = Guid.CreateVersion7(), Channel = OutboxChannel.Email, To = email, Subject = subject, Body = body, CreatedAt = time.GetUtcNow() });
    }
}
