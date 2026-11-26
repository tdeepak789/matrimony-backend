using Matrimony.Application.Common;
using Matrimony.Application.Discovery;
using Matrimony.Application.Profiles;
using Matrimony.Application.Subscriptions;
using Matrimony.Domain.Subscriptions;
using Matrimony.Infrastructure.Subscriptions;
using Matrimony.Domain.Members;
using Matrimony.Domain.Social;
using Matrimony.Infrastructure.Persistence;
using Matrimony.Infrastructure.Profiles;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Discovery;

/// <summary>
/// Who may see whom, and how a profile is shown to a given viewer. Every endpoint that returns another
/// member goes through here, so the visibility, block and photo-privacy rules live in one place.
/// </summary>
/// <summary>A member as shown to one viewer, after privacy and plan rules.</summary>
public sealed record BuiltMember(MemberCard Card, IReadOnlyList<ProfilePhotoUrl> Photos, int MorePhotosLocked, MemberProfile Profile, IReadOnlyList<Interest> Pair);

public sealed class MemberDirectory(AppDbContext db, PhotoService photos, PlanResolver plans, TimeProvider time)
{
    public DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    public Task<EffectivePlan> PlanAsync(Guid viewerId, CancellationToken ct) => plans.ForUserAsync(viewerId, ct);

    /// <summary>
    /// Members reachable through a share link: active, basics and tradition complete, not blocked either way.
    /// No gender rule, so families can share a profile with relatives who are members.
    /// </summary>
    public IQueryable<MemberProfile> Shareable(Guid viewerId)
        => db.MemberProfiles.AsNoTracking()
            .Where(p => p.UserId != viewerId && db.Users.Any(u => u.Id == p.UserId && u.IsActive)
                && p.FirstName != null && p.LastName != null && p.DateOfBirth != null && p.Gender != null && p.MaritalStatus != null
                && p.MotherTongueId != null && p.HeightCm != null
                && p.CasteId != null && p.Gothram != null && p.StarId != null && p.RasiId != null
                && (p.SubCasteId != null || !db.MetadataOptions.Any(o => o.ParentId == p.CasteId && o.IsActive))
                && !db.Blocks.Any(b => (b.BlockerId == viewerId && b.BlockedId == p.UserId) || (b.BlockerId == p.UserId && b.BlockedId == viewerId)));

    /// <summary>The signed-in member, who must have saved their basics (gender is needed to search).</summary>
    public async Task<MemberProfile> ViewerAsync(Guid viewerId, CancellationToken ct)
    {
        var p = await db.MemberProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == viewerId, ct);
        if (p is null || !p.BasicsCompleted || p.Gender is null)
            throw new AppException("basics_required", "Add your basic details to your profile first.", 409);
        return p;
    }

    /// <summary>
    /// Members of the opposite gender who are active, not blocked either way and have saved their basics.
    /// Used where a relationship already exists (interest lists, profile view after an interest).
    /// </summary>
    public IQueryable<MemberProfile> Reachable(MemberProfile viewer)
    {
        var viewerId = viewer.UserId;
        var wanted = viewer.Gender == Gender.Female ? Gender.Male : Gender.Female;
        return db.MemberProfiles.AsNoTracking()
            .Where(p => p.UserId != viewerId && p.Gender == wanted
                && db.Users.Any(u => u.Id == p.UserId && u.IsActive)
                && p.FirstName != null && p.LastName != null && p.DateOfBirth != null && p.MaritalStatus != null
                && p.MotherTongueId != null && p.HeightCm != null
                && !db.Blocks.Any(b => (b.BlockerId == viewerId && b.BlockedId == p.UserId) || (b.BlockerId == p.UserId && b.BlockedId == viewerId)));
    }

    /// <summary>Reachable members whose tradition details are complete: the ones shown in search.</summary>
    public IQueryable<MemberProfile> Visible(MemberProfile viewer)
        => Reachable(viewer).Where(p => p.CasteId != null && p.Gothram != null && p.StarId != null && p.RasiId != null
            && (p.SubCasteId != null || !db.MetadataOptions.Any(o => o.ParentId == p.CasteId && o.IsActive)));

    /// <summary>Interests between the viewer and the given members, in either direction.</summary>
    public async Task<ILookup<Guid, Interest>> InterestsWithAsync(Guid viewerId, IReadOnlyCollection<Guid> others, CancellationToken ct)
    {
        var list = await db.Interests.AsNoTracking()
            .Where(i => (i.SenderId == viewerId && others.Contains(i.ReceiverId)) || (i.ReceiverId == viewerId && others.Contains(i.SenderId)))
            .ToListAsync(ct);
        return list.ToLookup(i => i.SenderId == viewerId ? i.ReceiverId : i.SenderId);
    }

    /// <summary>The interest that describes the pair now: an active one if any, otherwise the latest.</summary>
    public static Interest? Current(IEnumerable<Interest> pair)
        => pair.OrderByDescending(i => i.Status is InterestStatus.Pending or InterestStatus.Accepted).ThenByDescending(i => i.UpdatedAt).FirstOrDefault();

    public static InterestInfo Info(Interest i, Guid viewerId)
        => new(i.Id, i.SenderId == viewerId ? InterestDirection.Sent : InterestDirection.Received, i.Status, i.UpdatedAt);

    /// <summary>Photo privacy, chosen by the photo owner (<paramref name="owner"/>).</summary>
    public static bool CanSeePhotos(MemberProfile owner, IEnumerable<Interest> pair) => owner.PhotoVisibility switch
    {
        PhotoVisibility.AllMembers => true,
        PhotoVisibility.AcceptedOnly => pair.Any(i => i.Status == InterestStatus.Accepted),
        PhotoVisibility.InterestSent => pair.Any(i => i.Status == InterestStatus.Accepted
            || (i.SenderId == owner.UserId && i.Status == InterestStatus.Pending)),
        _ => false,
    };

    public static string DisplayName(MemberProfile p)
        => $"{p.FirstName} {(string.IsNullOrEmpty(p.LastName) ? "" : p.LastName[0] + ".")}".Trim();

    /// <summary>
    /// Builds cards for the given profiles, in the same order. Photos follow the owner's privacy and the viewer's plan;
    /// fields the viewer's plan locks are returned empty and listed in <see cref="MemberCard.LockedFields"/>.
    /// </summary>
    public async Task<IReadOnlyList<BuiltMember>> BuildAsync(
        Guid viewerId, IReadOnlyList<MemberProfile> profiles, Application.Discovery.PartnerCriteria? prefs, bool allPhotos, CancellationToken ct)
    {
        if (profiles.Count == 0) return [];
        var plan = await plans.ForUserAsync(viewerId, ct);
        if (prefs is not null) prefs = Matching.WithoutLocked(prefs, plan);
        var locked = ProfileFields.All.Select(f => f.Key).Where(plan.IsLocked).ToList();
        bool L(string field) => plan.IsLocked(field);
        var ids = profiles.Select(p => p.UserId).ToList();

        var names = await NamesAsync(profiles, ct);
        var interests = await InterestsWithAsync(viewerId, ids, ct);
        var shortlisted = (await db.Shortlists.AsNoTracking().Where(s => s.UserId == viewerId && ids.Contains(s.TargetUserId))
            .Select(s => s.TargetUserId).ToListAsync(ct)).ToHashSet();
        var photoMap = await photos.UrlsForAsync(ids, allPhotos, ct);
        var total = prefs is null ? 0 : Matching.CriteriaCount(prefs);
        var today = Today;

        NamedRef? N(Guid? id) => id is not null && names.TryGetValue(id.Value, out var n) ? new NamedRef(id.Value, n) : null;
        string? Name(Guid? id) => id is not null && names.TryGetValue(id.Value, out var n) ? n : null;
        string? Join(params string?[] parts)
        {
            var s = string.Join(", ", parts.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
            return s.Length == 0 ? null : s;
        }

        var result = new List<BuiltMember>(profiles.Count);
        foreach (var p in profiles)
        {
            var pair = interests[p.UserId].ToList();
            var current = Current(pair);
            var all = photoMap.TryGetValue(p.UserId, out var list) ? list : [];
            var canSee = CanSeePhotos(p, pair);
            var access = all.Count == 0 ? PhotoAccess.None : canSee ? PhotoAccess.Visible : PhotoAccess.Hidden;
            IReadOnlyList<ProfilePhotoUrl> shown = access == PhotoAccess.Visible ? all : [];
            var morePhotosLocked = 0;
            if (plan.PhotoAccess == PlanPhotoAccess.PrimaryOnly && shown.Count > 1)
            {
                morePhotosLocked = shown.Count - 1;
                shown = shown.Take(1).ToList();
            }

            int? match = null;
            if (prefs is not null && total > 0)
                match = Matching.Percent(Matching.Evaluate(prefs, p, today).Count(m => m.Matched), total);

            var card = new MemberCard(
                p.UserId, DisplayName(p), p.Gender!.Value, p.DateOfBirth is { } dob ? Matching.Age(dob, today) : 0,
                L(ProfileFields.Height) ? null : p.HeightCm, p.MaritalStatus,
                N(p.MotherTongueId), N(p.CasteId), N(p.SubCasteId), N(p.StarId), N(p.RasiId),
                L(ProfileFields.Education) ? null : N(p.EducationId), L(ProfileFields.Occupation) ? null : N(p.OccupationId),
                WorkPlace: L(ProfileFields.WorkPlace) ? null : Join(p.WorkCityText ?? Name(p.WorkTownId) ?? Name(p.WorkCityId) ?? Name(p.WorkStateId), Name(p.WorkCountryId)),
                NativePlace: L(ProfileFields.NativePlace) ? null : Join(Name(p.NativeTownId) ?? Name(p.NativeCityId), Name(p.NativeStateId)),
                MatchPercent: match,
                PhotoAccess: access,
                PhotoUrl: shown.Count > 0 ? shown[0].ThumbUrl : null,
                Shortlisted: shortlisted.Contains(p.UserId),
                Interest: current is null ? null : Info(current, viewerId),
                LockedFields: locked);
            result.Add(new BuiltMember(card, shown, morePhotosLocked, p, pair));
        }
        return result;
    }

    private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<MemberProfile> profiles, CancellationToken ct)
    {
        var ids = profiles.SelectMany(p => new[]
            {
                p.MotherTongueId, p.CasteId, p.SubCasteId, p.StarId, p.RasiId, p.EducationId, p.OccupationTypeId, p.OccupationId,
                p.NativeStateId, p.NativeCityId, p.NativeTownId, p.WorkCountryId, p.WorkStateId, p.WorkCityId, p.WorkTownId, p.DietId,
            })
            .Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();
        return await db.MetadataOptions.AsNoTracking().Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Name, ct);
    }
}
