using System.ComponentModel.DataAnnotations;
using Matrimony.Application.Profiles;
using Matrimony.Domain.Members;
using Matrimony.Domain.Social;

namespace Matrimony.Application.Discovery;

/// <summary>
/// Partner criteria, used both for saved partner preferences and for search filters.
/// A null range bound or an empty / missing list means "Any".
/// </summary>
public sealed record PartnerCriteria(
    [Range(18, 100)] int? AgeMin = null,
    [Range(18, 100)] int? AgeMax = null,
    [Range(120, 230)] int? HeightMinCm = null,
    [Range(120, 230)] int? HeightMaxCm = null,
    [Range(0, 10000)] int? IncomeMinLakh = null,
    [Range(0, 10000)] int? IncomeMaxLakh = null,
    [MaxLength(3)] IReadOnlyList<MaritalStatus>? MaritalStatuses = null,
    [MaxLength(50)] IReadOnlyList<Guid>? MotherTongueIds = null,
    [MaxLength(50)] IReadOnlyList<Guid>? CasteIds = null,
    [MaxLength(100)] IReadOnlyList<Guid>? SubCasteIds = null,
    [MaxLength(27)] IReadOnlyList<Guid>? StarIds = null,
    [MaxLength(12)] IReadOnlyList<Guid>? RasiIds = null,
    [MaxLength(50)] IReadOnlyList<Guid>? EducationIds = null,
    [MaxLength(50)] IReadOnlyList<Guid>? OccupationTypeIds = null,
    [MaxLength(100)] IReadOnlyList<Guid>? OccupationIds = null,
    [MaxLength(20)] IReadOnlyList<Guid>? DietIds = null,
    [MaxLength(50)] IReadOnlyList<Guid>? WorkCountryIds = null,
    [MaxLength(40)] IReadOnlyList<Guid>? NativeStateIds = null);

public enum DiscoverSort { BestMatch = 1, Newest = 2 }

public sealed record DiscoverRequest(
    PartnerCriteria? Filters,
    DiscoverSort Sort = DiscoverSort.BestMatch,
    [Range(1, 1000)] int Page = 1,
    [Range(1, 48)] int PageSize = 12);

/// <summary>Whether the viewer may see the member's photos.</summary>
public enum PhotoAccess
{
    /// <summary>The member has not added a photo.</summary>
    None = 1,
    Visible = 2,

    /// <summary>The member has photos but their privacy setting hides them from this viewer.</summary>
    Hidden = 3,
}

public enum InterestDirection { Sent = 1, Received = 2 }

/// <summary>The interest between the viewer and another member, seen from the viewer's side.</summary>
public sealed record InterestInfo(Guid Id, InterestDirection Direction, InterestStatus Status, DateTimeOffset UpdatedAt);

/// <summary>A profile summary for result lists. Never contains contact details or the date of birth.</summary>
public sealed record MemberCard(
    Guid UserId,
    string DisplayName,
    Gender Gender,
    int Age,
    int? HeightCm,
    MaritalStatus? MaritalStatus,
    NamedRef? MotherTongue,
    NamedRef? Caste,
    NamedRef? SubCaste,
    NamedRef? Star,
    NamedRef? Rasi,
    NamedRef? Education,
    NamedRef? Occupation,
    string? WorkPlace,
    string? NativePlace,
    int? MatchPercent,
    PhotoAccess PhotoAccess,
    string? PhotoUrl,
    bool Shortlisted,
    InterestInfo? Interest,
    /// <summary>Field keys hidden by the viewer's plan. Their values above are null.</summary>
    IReadOnlyList<string> LockedFields);

public sealed record DiscoverResponse(IReadOnlyList<MemberCard> Items, int Total, int Page, int PageSize, bool HasPreferences);

public sealed record MatchItem(string Criterion, bool Matched);

public sealed record ProfilePhotoUrl(Guid Id, string ThumbUrl, string LargeUrl);

/// <summary>Whether the viewer sees the member's phone and email.</summary>
public enum ContactState
{
    Visible = 1,

    /// <summary>The viewer's plan shows contact details once an interest between the two is accepted.</summary>
    AfterAcceptance = 2,

    /// <summary>The viewer's plan never shows contact details.</summary>
    Locked = 3,
}

public sealed record ContactInfo(string? Phone, string? Email);

/// <summary>Full profile of another member, as the viewer is allowed to see it.</summary>
public sealed record ProfileView(
    MemberCard Card,
    ProfileCreatedFor CreatedFor,
    TimeOnly? TimeOfBirth,
    string? Gothram,
    NamedRef? OccupationType,
    int? AnnualIncomeLakh,
    NamedRef? Diet,
    string? About,
    IReadOnlyList<ProfilePhotoUrl> Photos,
    /// <summary>Photos the owner shares with the viewer but the viewer's plan does not include.</summary>
    int MorePhotosLocked,
    ContactState ContactState,
    ContactInfo? Contact,
    IReadOnlyList<MatchItem> Match);

public interface IDiscoveryService
{
    Task<DiscoverResponse> SearchAsync(Guid viewerId, DiscoverRequest request, CancellationToken ct);
    Task<ProfileView> GetProfileAsync(Guid viewerId, Guid userId, CancellationToken ct);

    /// <summary>Opens a profile through a share link (any signed-in member; the viewer's plan still applies).</summary>
    Task<ProfileView> GetSharedProfileAsync(Guid viewerId, string token, CancellationToken ct);
    Task<PartnerCriteria> GetPreferencesAsync(Guid userId, CancellationToken ct);
    Task<PartnerCriteria> SavePreferencesAsync(Guid userId, PartnerCriteria criteria, CancellationToken ct);
}

// ---------- interests ----------

public enum InterestBox { Received = 1, Sent = 2, Accepted = 3 }

public sealed record SendInterestRequest(Guid ToUserId);

public sealed record InterestItem(InterestInfo Interest, MemberCard Member);

public sealed record InterestCounts(int ReceivedPending, int SentPending, int Accepted);

public interface IInterestService
{
    Task<InterestInfo> SendAsync(Guid senderId, Guid toUserId, CancellationToken ct);
    Task<InterestInfo> AcceptAsync(Guid userId, Guid interestId, CancellationToken ct);
    Task<InterestInfo> DeclineAsync(Guid userId, Guid interestId, CancellationToken ct);
    Task<InterestInfo> WithdrawAsync(Guid userId, Guid interestId, CancellationToken ct);
    Task<InterestInfo> RevokeAsync(Guid userId, Guid interestId, CancellationToken ct);
    Task<IReadOnlyList<InterestItem>> ListAsync(Guid userId, InterestBox box, CancellationToken ct);
    Task<InterestCounts> CountsAsync(Guid userId, CancellationToken ct);
}

// ---------- shortlist, block, report ----------

public sealed record BlockedMember(Guid UserId, string DisplayName, DateTimeOffset BlockedAt);

public sealed record ReportRequest(
    Guid UserId,
    ReportReason Reason,
    [StringLength(1000)] string? Details,
    bool AlsoBlock = false);

public interface ISocialService
{
    Task AddToShortlistAsync(Guid userId, Guid targetId, CancellationToken ct);
    Task RemoveFromShortlistAsync(Guid userId, Guid targetId, CancellationToken ct);
    Task<IReadOnlyList<MemberCard>> ListShortlistAsync(Guid userId, CancellationToken ct);

    Task BlockAsync(Guid userId, Guid targetId, CancellationToken ct);
    Task UnblockAsync(Guid userId, Guid targetId, CancellationToken ct);
    Task<IReadOnlyList<BlockedMember>> ListBlockedAsync(Guid userId, CancellationToken ct);

    Task ReportAsync(Guid userId, ReportRequest request, CancellationToken ct);
}
