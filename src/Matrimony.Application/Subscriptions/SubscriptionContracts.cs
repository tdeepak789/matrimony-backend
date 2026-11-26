using System.ComponentModel.DataAnnotations;
using Matrimony.Domain.Subscriptions;

namespace Matrimony.Application.Subscriptions;

public sealed record CatalogItem(string Key, string Label);

public sealed record PlanCatalog(IReadOnlyList<CatalogItem> Fields, IReadOnlyList<CatalogItem> Features);

public sealed record PlanSummary(
    Guid Id,
    string Name,
    string? Description,
    int DisplayOrder,
    bool IsHidden,
    bool IsDefault,
    int? DurationDays,
    IReadOnlyList<string> LockedFields,
    PlanPhotoAccess PhotoAccess,
    PlanContactAccess ContactAccess,
    IReadOnlyList<string> Features);

public sealed record UpgradeRequestItem(
    Guid Id,
    Guid UserId,
    string MemberName,
    string? MemberEmail,
    Guid PlanId,
    string PlanName,
    string CurrentPlanName,
    string? Message,
    UpgradeRequestStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? HandledAt,
    string? AdminNote);

/// <summary>The signed-in member's plan, what it allows, and the plans they can ask for.</summary>
public sealed record MySubscriptionResponse(
    PlanSummary Plan,
    DateTimeOffset? ExpiresAt,
    bool OnDefaultPlan,
    IReadOnlyList<PlanSummary> AvailablePlans,
    UpgradeRequestItem? OpenRequest,
    PlanCatalog Catalog);

public sealed record CreateUpgradeRequest(Guid PlanId, [StringLength(500)] string? Message);

public sealed record ShareLinkResponse(string Token, DateTimeOffset CreatedAt);

/// <summary>The plan that applies to a member right now (an expired plan falls back to the default).</summary>
public sealed record EffectivePlan(
    Guid PlanId,
    string Name,
    IReadOnlySet<string> LockedFields,
    PlanPhotoAccess PhotoAccess,
    PlanContactAccess ContactAccess,
    IReadOnlySet<string> Features,
    DateTimeOffset? ExpiresAt,
    bool IsDefault)
{
    public bool IsLocked(string field) => LockedFields.Contains(field);
    public bool Has(string feature) => Features.Contains(feature);
}

// ---------- admin ----------

public sealed record UpdatePlanRequest(
    [Required, StringLength(40, MinimumLength = 2)] string Name,
    [StringLength(300)] string? Description,
    bool IsHidden,
    [Range(1, 3650)] int? DurationDays,
    [Required] IReadOnlyList<string> LockedFields,
    PlanPhotoAccess PhotoAccess,
    PlanContactAccess ContactAccess,
    [Required] IReadOnlyList<string> Features);

public sealed record AdminMemberItem(
    Guid UserId,
    string Name,
    string? Email,
    string? Phone,
    bool IsActive,
    Guid? AssignedPlanId,
    string EffectivePlanName,
    DateTimeOffset? ExpiresAt,
    bool Expired);

/// <summary>Assigns a plan. A null expiry means until changed; assigning the default plan removes the paid plan.</summary>
public sealed record AssignPlanRequest(Guid PlanId, DateTimeOffset? ExpiresAt);

public sealed record HandleUpgradeRequest(DateTimeOffset? ExpiresAt, [StringLength(500)] string? Note);

public interface IPlanResolver
{
    Task<EffectivePlan> ForUserAsync(Guid userId, CancellationToken ct);
    void Invalidate();
}

public interface ISubscriptionService
{
    Task<MySubscriptionResponse> GetMineAsync(Guid userId, CancellationToken ct);
    Task<UpgradeRequestItem> RequestUpgradeAsync(Guid userId, CreateUpgradeRequest request, CancellationToken ct);
    Task CancelRequestAsync(Guid userId, Guid requestId, CancellationToken ct);

    Task<ShareLinkResponse?> GetShareLinkAsync(Guid userId, CancellationToken ct);
    Task<ShareLinkResponse> CreateShareLinkAsync(Guid userId, CancellationToken ct);
    Task RevokeShareLinkAsync(Guid userId, CancellationToken ct);

    // admin
    PlanCatalog Catalog();
    Task<IReadOnlyList<PlanSummary>> ListPlansAsync(CancellationToken ct);
    Task<PlanSummary> UpdatePlanAsync(Guid actorId, Guid planId, UpdatePlanRequest request, CancellationToken ct);
    Task MakeDefaultAsync(Guid actorId, Guid planId, CancellationToken ct);
    Task<IReadOnlyList<AdminMemberItem>> SearchMembersAsync(string? search, CancellationToken ct);
    Task<AdminMemberItem> AssignPlanAsync(Guid actorId, Guid userId, AssignPlanRequest request, CancellationToken ct);
    Task<IReadOnlyList<UpgradeRequestItem>> ListRequestsAsync(UpgradeRequestStatus? status, CancellationToken ct);
    Task<UpgradeRequestItem> ApproveAsync(Guid actorId, Guid requestId, HandleUpgradeRequest request, CancellationToken ct);
    Task<UpgradeRequestItem> RejectAsync(Guid actorId, Guid requestId, HandleUpgradeRequest request, CancellationToken ct);
}
