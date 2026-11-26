using Matrimony.Application.Common;
using Matrimony.Application.Discovery;
using Matrimony.Application.Profiles;
using Matrimony.Domain.Matching;
using Matrimony.Domain.Metadata;
using Matrimony.Domain.Social;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Discovery;

public sealed class DiscoveryService(AppDbContext db, MemberDirectory directory, TimeProvider time) : IDiscoveryService
{
    public async Task<DiscoverResponse> SearchAsync(Guid viewerId, DiscoverRequest request, CancellationToken ct)
    {
        var viewer = await directory.ViewerAsync(viewerId, ct);
        var filters = Matching.Normalize(request.Filters ?? new PartnerCriteria());
        var plan = await directory.PlanAsync(viewerId, ct);
        Matching.EnsureNoLockedFilters(filters, plan);
        var prefs = Matching.WithoutLocked(await LoadCriteriaAsync(viewerId, ct), plan);
        var today = directory.Today;

        var query = Matching.Filter(directory.Visible(viewer), filters, today);
        var total = await query.CountAsync(ct);

        var scored = Matching.Score(query, prefs, today);
        var ordered = request.Sort == DiscoverSort.Newest
            ? scored.OrderByDescending(s => s.Profile.CreatedAt).ThenBy(s => s.Profile.UserId)
            : scored.OrderByDescending(s => s.Score).ThenByDescending(s => s.Profile.UpdatedAt).ThenBy(s => s.Profile.UserId);

        var page = await ordered.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(s => s.Profile).ToListAsync(ct);
        var cards = await directory.BuildAsync(viewerId, page, prefs, allPhotos: false, ct);

        return new DiscoverResponse(cards.Select(c => c.Card).ToList(), total, request.Page, request.PageSize,
            HasPreferences: Matching.CriteriaCount(prefs) > 0);
    }

    public async Task<ProfileView> GetProfileAsync(Guid viewerId, Guid userId, CancellationToken ct)
    {
        var viewer = await directory.ViewerAsync(viewerId, ct);

        // Visible in search, or reachable because the two members already share an interest.
        var profile = await directory.Visible(viewer).FirstOrDefaultAsync(p => p.UserId == userId, ct)
            ?? await directory.Reachable(viewer)
                .Where(p => p.UserId == userId && db.Interests.Any(i =>
                    (i.SenderId == viewerId && i.ReceiverId == userId) || (i.SenderId == userId && i.ReceiverId == viewerId)))
                .FirstOrDefaultAsync(ct)
            ?? throw new AppException("not_found", "This profile is not available.", 404);

        return await ToViewAsync(viewerId, profile, ct);
    }

    public async Task<ProfileView> GetSharedProfileAsync(Guid viewerId, string token, CancellationToken ct)
    {
        await directory.ViewerAsync(viewerId, ct);
        var ownerId = await db.ShareLinks.AsNoTracking()
            .Where(l => l.Token == token && l.RevokedAt == null).Select(l => (Guid?)l.UserId).FirstOrDefaultAsync(ct);
        if (ownerId == viewerId) throw new AppException("own_profile", "This is your own share link.", 409);
        var profile = ownerId is null ? null : await directory.Shareable(viewerId).FirstOrDefaultAsync(p => p.UserId == ownerId, ct);

        // The owner's plan must still include sharing; a switched-off feature behaves like a revoked link.
        if (profile is null || !(await directory.PlanAsync(profile.UserId, ct)).Has(Domain.Subscriptions.PlanFeatures.ShareProfileLink))
            throw new AppException("not_found", "This link is no longer valid.", 404);
        return await ToViewAsync(viewerId, profile, ct);
    }

    /// <summary>Full profile for the viewer: plan locks, photo limits and contact rules applied.</summary>
    private async Task<ProfileView> ToViewAsync(Guid viewerId, Domain.Members.MemberProfile profile, CancellationToken ct)
    {
        var plan = await directory.PlanAsync(viewerId, ct);
        var prefs = Matching.WithoutLocked(await LoadCriteriaAsync(viewerId, ct), plan);
        var built = (await directory.BuildAsync(viewerId, [profile], prefs, allPhotos: true, ct))[0];
        var p = built.Profile;
        bool L(string field) => plan.IsLocked(field);

        var extra = new[] { p.OccupationTypeId, p.DietId }.Where(i => i is not null).Select(i => i!.Value).ToList();
        var names = await db.MetadataOptions.AsNoTracking().Where(o => extra.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Name, ct);
        NamedRef? N(Guid? id) => id is not null && names.TryGetValue(id.Value, out var n) ? new NamedRef(id.Value, n) : null;

        // Contact details: by plan, and for "after accepted" only once an interest between the two is accepted.
        var accepted = built.Pair.Any(i => i.Status == InterestStatus.Accepted);
        var contactState = plan.ContactAccess switch
        {
            Domain.Subscriptions.PlanContactAccess.Always => ContactState.Visible,
            Domain.Subscriptions.PlanContactAccess.AfterAccepted => accepted ? ContactState.Visible : ContactState.AfterAcceptance,
            _ => ContactState.Locked,
        };
        ContactInfo? contact = null;
        if (contactState == ContactState.Visible)
        {
            var u = await db.Users.AsNoTracking().Where(x => x.Id == p.UserId).Select(x => new { x.PhoneNumber, x.Email }).FirstAsync(ct);
            contact = new ContactInfo(u.PhoneNumber, u.Email);
        }

        return new ProfileView(built.Card, p.CreatedFor,
            L(Domain.Subscriptions.ProfileFields.TimeOfBirth) ? null : p.TimeOfBirth,
            L(Domain.Subscriptions.ProfileFields.Gothram) ? null : p.Gothram,
            L(Domain.Subscriptions.ProfileFields.OccupationType) ? null : N(p.OccupationTypeId),
            L(Domain.Subscriptions.ProfileFields.Income) ? null : p.AnnualIncomeLakh,
            L(Domain.Subscriptions.ProfileFields.Diet) ? null : N(p.DietId),
            L(Domain.Subscriptions.ProfileFields.About) ? null : p.About,
            built.Photos, built.MorePhotosLocked, contactState, contact,
            Matching.Evaluate(prefs, p, directory.Today));
    }

    public async Task<PartnerCriteria> GetPreferencesAsync(Guid userId, CancellationToken ct)
        => await LoadCriteriaAsync(userId, ct);

    public async Task<PartnerCriteria> SavePreferencesAsync(Guid userId, PartnerCriteria criteria, CancellationToken ct)
    {
        var c = Matching.Normalize(criteria);
        await ValidateIdsAsync(c, ct);

        var pref = await db.PartnerPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (pref is null)
        {
            pref = new PartnerPreference { UserId = userId };
            db.PartnerPreferences.Add(pref);
        }
        Matching.Apply(pref, c);
        pref.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Matching.ToCriteria(pref);
    }

    private async Task<PartnerCriteria> LoadCriteriaAsync(Guid userId, CancellationToken ct)
        => Matching.ToCriteria(await db.PartnerPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct));

    /// <summary>Every id must exist in the right list. Hidden values are allowed so older preferences keep working.</summary>
    private async Task ValidateIdsAsync(PartnerCriteria c, CancellationToken ct)
    {
        var expected = new (IReadOnlyList<Guid> Ids, MetadataCategory Category, string Label)[]
        {
            (c.MotherTongueIds!, MetadataCategory.MotherTongue, "mother tongue"), (c.CasteIds!, MetadataCategory.Caste, "caste"),
            (c.SubCasteIds!, MetadataCategory.SubCaste, "sub-caste"), (c.StarIds!, MetadataCategory.Star, "star"),
            (c.RasiIds!, MetadataCategory.Rasi, "rasi"), (c.EducationIds!, MetadataCategory.Education, "education"),
            (c.OccupationTypeIds!, MetadataCategory.OccupationType, "occupation type"),
            (c.OccupationIds!, MetadataCategory.Occupation, "occupation"), (c.DietIds!, MetadataCategory.Diet, "food habit"),
            (c.WorkCountryIds!, MetadataCategory.Country, "country"), (c.NativeStateIds!, MetadataCategory.State, "native state"),
        };
        var all = expected.SelectMany(e => e.Ids).Distinct().ToList();
        if (all.Count == 0) return;
        var categories = await db.MetadataOptions.AsNoTracking().Where(o => all.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Category, ct);
        foreach (var (ids, category, label) in expected)
            if (ids.Any(id => !categories.TryGetValue(id, out var cat) || cat != category))
                throw new AppException("invalid_option", $"Choose a valid {label}.");
    }
}

public sealed class InterestService(AppDbContext db, MemberDirectory directory, TimeProvider time) : IInterestService
{
    /// <summary>Stops one account from spamming the whole member base.</summary>
    private const int DailySendLimit = 30;

    public async Task<InterestInfo> SendAsync(Guid senderId, Guid toUserId, CancellationToken ct)
    {
        var viewer = await directory.ViewerAsync(senderId, ct);
        // The sender must be visible too: members should not receive interests from hidden profiles.
        var senderComplete = await db.MemberProfiles.AsNoTracking().Where(p => p.UserId == senderId)
            .AnyAsync(p => p.CasteId != null && p.Gothram != null && p.StarId != null && p.RasiId != null
                && (p.SubCasteId != null || !db.MetadataOptions.Any(o => o.ParentId == p.CasteId && o.IsActive)), ct);
        if (!senderComplete)
            throw new AppException("profile_hidden", "Complete your tradition details so others can see your profile before sending interests.", 409);

        if (!await directory.Visible(viewer).AnyAsync(p => p.UserId == toUserId, ct))
            throw new AppException("not_found", "This profile is not available.", 404);

        var now = time.GetUtcNow();
        var sentToday = await db.Interests.CountAsync(i => i.SenderId == senderId && i.CreatedAt > now.AddDays(-1), ct);
        if (sentToday >= DailySendLimit)
            throw new AppException("interest_limit", $"You can send up to {DailySendLimit} interests a day. Please try again tomorrow.", 429);

        var reverse = await db.Interests.FirstOrDefaultAsync(i => i.SenderId == toUserId && i.ReceiverId == senderId, ct);
        if (reverse?.Status == InterestStatus.Pending)
            throw new AppException("interest_received", "This member has already sent you an interest. Accept it instead.", 409);
        if (reverse?.Status == InterestStatus.Accepted)
            throw new AppException("already_connected", "You are already connected with this member.", 409);

        var existing = await db.Interests.FirstOrDefaultAsync(i => i.SenderId == senderId && i.ReceiverId == toUserId, ct);
        if (existing is not null)
        {
            switch (existing.Status)
            {
                case InterestStatus.Pending: throw new AppException("already_sent", "You have already sent an interest to this member.", 409);
                case InterestStatus.Accepted: throw new AppException("already_connected", "You are already connected with this member.", 409);
                case InterestStatus.Declined: throw new AppException("declined", "This member declined your interest earlier.", 409);
                case InterestStatus.Revoked: throw new AppException("revoked", "This connection was ended earlier, so a new interest cannot be sent.", 409);
            }
            existing.Status = InterestStatus.Pending; // a withdrawn interest may be sent again
            existing.CreatedAt = now;
            existing.UpdatedAt = now;
            existing.UpdatedById = senderId;
        }
        else
        {
            existing = new Interest
            {
                Id = Guid.CreateVersion7(), SenderId = senderId, ReceiverId = toUserId, Status = InterestStatus.Pending,
                CreatedAt = now, UpdatedAt = now, UpdatedById = senderId,
            };
            db.Interests.Add(existing);
        }

        await NotifyAsync(toUserId, $"{MemberDirectory.DisplayName(viewer)} sent you an interest",
            $"{MemberDirectory.DisplayName(viewer)} is interested in your profile on Shubh Vivah. Sign in to view their profile and reply.", ct);
        await db.SaveChangesAsync(ct);
        return MemberDirectory.Info(existing, senderId);
    }

    public Task<InterestInfo> AcceptAsync(Guid userId, Guid interestId, CancellationToken ct)
        => ChangeAsync(userId, interestId, i => i.ReceiverId == userId, InterestStatus.Pending, InterestStatus.Accepted, notifySender: true, ct);

    public Task<InterestInfo> DeclineAsync(Guid userId, Guid interestId, CancellationToken ct)
        => ChangeAsync(userId, interestId, i => i.ReceiverId == userId, InterestStatus.Pending, InterestStatus.Declined, notifySender: false, ct);

    public Task<InterestInfo> WithdrawAsync(Guid userId, Guid interestId, CancellationToken ct)
        => ChangeAsync(userId, interestId, i => i.SenderId == userId, InterestStatus.Pending, InterestStatus.Withdrawn, notifySender: false, ct);

    public Task<InterestInfo> RevokeAsync(Guid userId, Guid interestId, CancellationToken ct)
        => ChangeAsync(userId, interestId, i => i.SenderId == userId || i.ReceiverId == userId, InterestStatus.Accepted, InterestStatus.Revoked, notifySender: false, ct);

    private async Task<InterestInfo> ChangeAsync(Guid userId, Guid interestId, Func<Interest, bool> allowed,
        InterestStatus from, InterestStatus to, bool notifySender, CancellationToken ct)
    {
        var i = await db.Interests.FirstOrDefaultAsync(x => x.Id == interestId, ct);
        if (i is null || !allowed(i)) throw new AppException("not_found", "Interest not found.", 404);
        var other = i.SenderId == userId ? i.ReceiverId : i.SenderId;
        if (await db.Blocks.AnyAsync(b => (b.BlockerId == userId && b.BlockedId == other) || (b.BlockerId == other && b.BlockedId == userId), ct))
            throw new AppException("not_found", "Interest not found.", 404);
        if (i.Status != from)
            throw new AppException("interest_state", "This interest has already changed. Refresh to see its latest status.", 409);

        i.Status = to;
        i.UpdatedAt = time.GetUtcNow();
        i.UpdatedById = userId;

        if (notifySender)
        {
            var me = await db.MemberProfiles.AsNoTracking().FirstAsync(p => p.UserId == userId, ct);
            await NotifyAsync(i.SenderId, $"{MemberDirectory.DisplayName(me)} accepted your interest",
                $"Good news: {MemberDirectory.DisplayName(me)} accepted your interest on Shubh Vivah. Sign in to view their profile.", ct);
        }
        await db.SaveChangesAsync(ct);
        return MemberDirectory.Info(i, userId);
    }

    public async Task<IReadOnlyList<InterestItem>> ListAsync(Guid userId, InterestBox box, CancellationToken ct)
    {
        var viewer = await directory.ViewerAsync(userId, ct);
        var q = db.Interests.AsNoTracking();
        q = box switch
        {
            InterestBox.Received => q.Where(i => i.ReceiverId == userId && i.Status == InterestStatus.Pending),
            InterestBox.Sent => q.Where(i => i.SenderId == userId && (i.Status == InterestStatus.Pending || i.Status == InterestStatus.Declined)),
            _ => q.Where(i => (i.SenderId == userId || i.ReceiverId == userId) && i.Status == InterestStatus.Accepted),
        };
        var interests = await q.OrderByDescending(i => i.UpdatedAt).Take(200).ToListAsync(ct);
        var otherIds = interests.Select(i => i.SenderId == userId ? i.ReceiverId : i.SenderId).ToList();

        var profiles = await directory.Reachable(viewer).Where(p => otherIds.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, ct);
        var ordered = otherIds.Where(profiles.ContainsKey).Select(id => profiles[id]).ToList();
        var prefs = Matching.ToCriteria(await db.PartnerPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct));
        var cards = (await directory.BuildAsync(userId, ordered, prefs, allPhotos: false, ct)).ToDictionary(c => c.Profile.UserId, c => c.Card);

        return interests
            .Select(i => (Interest: i, Other: i.SenderId == userId ? i.ReceiverId : i.SenderId))
            .Where(x => cards.ContainsKey(x.Other))
            .Select(x => new InterestItem(MemberDirectory.Info(x.Interest, userId), cards[x.Other]))
            .ToList();
    }

    public async Task<InterestCounts> CountsAsync(Guid userId, CancellationToken ct)
    {
        var rows = await db.Interests.AsNoTracking()
            .Where(i => (i.SenderId == userId || i.ReceiverId == userId) && (i.Status == InterestStatus.Pending || i.Status == InterestStatus.Accepted))
            .Where(i => !db.Blocks.Any(b => (b.BlockerId == i.SenderId && b.BlockedId == i.ReceiverId) || (b.BlockerId == i.ReceiverId && b.BlockedId == i.SenderId)))
            .Select(i => new { i.SenderId, i.Status })
            .ToListAsync(ct);
        return new InterestCounts(
            rows.Count(r => r.SenderId != userId && r.Status == InterestStatus.Pending),
            rows.Count(r => r.SenderId == userId && r.Status == InterestStatus.Pending),
            rows.Count(r => r.Status == InterestStatus.Accepted));
    }

    private async Task NotifyAsync(Guid userId, string subject, string body, CancellationToken ct)
    {
        var email = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(email)) return;
        db.Outbox.Add(new Domain.Messaging.OutboxMessage
        {
            Id = Guid.CreateVersion7(), Channel = Domain.Messaging.OutboxChannel.Email, To = email, Subject = subject, Body = body,
            CreatedAt = time.GetUtcNow(),
        });
    }
}

public sealed class SocialService(AppDbContext db, MemberDirectory directory, TimeProvider time) : ISocialService
{
    private const int DailyReportLimit = 10;

    public async Task AddToShortlistAsync(Guid userId, Guid targetId, CancellationToken ct)
    {
        var viewer = await directory.ViewerAsync(userId, ct);
        if (!await directory.Visible(viewer).AnyAsync(p => p.UserId == targetId, ct))
            throw new AppException("not_found", "This profile is not available.", 404);
        if (await db.Shortlists.AnyAsync(s => s.UserId == userId && s.TargetUserId == targetId, ct)) return;
        if (await db.Shortlists.CountAsync(s => s.UserId == userId, ct) >= 500)
            throw new AppException("shortlist_full", "Your shortlist is full. Remove some profiles first.", 409);
        db.Shortlists.Add(new ShortlistEntry { UserId = userId, TargetUserId = targetId, CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveFromShortlistAsync(Guid userId, Guid targetId, CancellationToken ct)
        => await db.Shortlists.Where(s => s.UserId == userId && s.TargetUserId == targetId).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<MemberCard>> ListShortlistAsync(Guid userId, CancellationToken ct)
    {
        var viewer = await directory.ViewerAsync(userId, ct);
        var ids = await db.Shortlists.AsNoTracking().Where(s => s.UserId == userId).OrderByDescending(s => s.CreatedAt)
            .Select(s => s.TargetUserId).ToListAsync(ct);
        var profiles = await directory.Visible(viewer).Where(p => ids.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, ct);
        var ordered = ids.Where(profiles.ContainsKey).Select(id => profiles[id]).ToList();
        var prefs = Matching.ToCriteria(await db.PartnerPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct));
        return (await directory.BuildAsync(userId, ordered, prefs, allPhotos: false, ct)).Select(c => c.Card).ToList();
    }

    public async Task BlockAsync(Guid userId, Guid targetId, CancellationToken ct)
    {
        await EnsureOtherMemberAsync(userId, targetId, ct);
        if (await db.Blocks.AnyAsync(b => b.BlockerId == userId && b.BlockedId == targetId, ct)) return;
        db.Blocks.Add(new Block { BlockerId = userId, BlockedId = targetId, CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(ct);
        // Shortlists between the two are no longer useful once one has blocked the other.
        await db.Shortlists.Where(s => (s.UserId == userId && s.TargetUserId == targetId) || (s.UserId == targetId && s.TargetUserId == userId))
            .ExecuteDeleteAsync(ct);
    }

    public async Task UnblockAsync(Guid userId, Guid targetId, CancellationToken ct)
        => await db.Blocks.Where(b => b.BlockerId == userId && b.BlockedId == targetId).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<BlockedMember>> ListBlockedAsync(Guid userId, CancellationToken ct)
    {
        var rows = await (from b in db.Blocks.AsNoTracking()
                          join p in db.MemberProfiles.AsNoTracking() on b.BlockedId equals p.UserId
                          where b.BlockerId == userId
                          orderby b.CreatedAt descending
                          select new { Profile = p, b.CreatedAt }).ToListAsync(ct);
        return rows.Select(r => new BlockedMember(r.Profile.UserId, MemberDirectory.DisplayName(r.Profile), r.CreatedAt)).ToList();
    }

    public async Task ReportAsync(Guid userId, ReportRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(request.Reason)) throw new AppException("invalid_option", "Choose a reason.");
        await EnsureOtherMemberAsync(userId, request.UserId, ct);
        var now = time.GetUtcNow();
        if (await db.ProfileReports.CountAsync(r => r.ReporterId == userId && r.CreatedAt > now.AddDays(-1), ct) >= DailyReportLimit)
            throw new AppException("report_limit", "You have sent many reports today. Our team will review them; please try again tomorrow.", 429);

        db.ProfileReports.Add(new ProfileReport
        {
            Id = Guid.CreateVersion7(), ReporterId = userId, ReportedId = request.UserId, Reason = request.Reason,
            Details = string.IsNullOrWhiteSpace(request.Details) ? null : request.Details.Trim(), CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);
        if (request.AlsoBlock) await BlockAsync(userId, request.UserId, ct);
    }

    private async Task EnsureOtherMemberAsync(Guid userId, Guid targetId, CancellationToken ct)
    {
        if (userId == targetId) throw new AppException("invalid_target", "You cannot do this to your own profile.");
        if (!await db.MemberProfiles.AnyAsync(p => p.UserId == targetId, ct))
            throw new AppException("not_found", "This profile is not available.", 404);
    }
}
