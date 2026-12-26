using Matrimony.Api.Infrastructure;
using Matrimony.Application.Discovery;
using Matrimony.Application.Subscriptions;
using Matrimony.Domain.Staff;
using Matrimony.Domain.Subscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Matrimony.Api.Controllers;

/// <summary>The signed-in member's plan, upgrade requests and share link.</summary>
[ApiController]
[Authorize]
[Route("api/v1/me")]
[Produces("application/json")]
public class MySubscriptionController(ISubscriptionService subscriptions) : ControllerBase
{
    [HttpGet("subscription")]
    public async Task<ActionResult<MySubscriptionResponse>> Get(CancellationToken ct)
        => await subscriptions.GetMineAsync(User.GetUserId(), ct);

    /// <summary>Asks staff to move the member to another plan (no online payment yet).</summary>
    [HttpPost("upgrade-requests")]
    [Consumes("application/json")]
    public async Task<ActionResult<UpgradeRequestItem>> RequestUpgrade(CreateUpgradeRequest request, CancellationToken ct)
        => await subscriptions.RequestUpgradeAsync(User.GetUserId(), request, ct);

    [HttpPost("upgrade-requests/{id:guid}/cancel")]
    public async Task<IActionResult> CancelRequest(Guid id, CancellationToken ct)
    {
        await subscriptions.CancelRequestAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    /// <summary>The active share link, or 204 when there is none. 404 when the plan does not include sharing.</summary>
    [HttpGet("share-link")]
    public async Task<ActionResult<ShareLinkResponse>> GetShareLink(CancellationToken ct)
    {
        var link = await subscriptions.GetShareLinkAsync(User.GetUserId(), ct);
        return link is null ? NoContent() : link;
    }

    /// <summary>Creates a new share link; any previous link stops working.</summary>
    [HttpPost("share-link")]
    public async Task<ActionResult<ShareLinkResponse>> CreateShareLink(CancellationToken ct)
        => await subscriptions.CreateShareLinkAsync(User.GetUserId(), ct);

    [HttpDelete("share-link")]
    public async Task<IActionResult> RevokeShareLink(CancellationToken ct)
    {
        await subscriptions.RevokeShareLinkAsync(User.GetUserId(), ct);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/v1/shared")]
[Produces("application/json")]
public class SharedProfileController(IDiscoveryService discovery) : ControllerBase
{
    /// <summary>Opens a profile from a share link. Sign-in is required; the viewer's own plan still applies.</summary>
    [HttpGet("{token}")]
    public async Task<ActionResult<ProfileView>> Get(string token, CancellationToken ct)
        => await discovery.GetSharedProfileAsync(User.GetUserId(), token, ct);
}

/// <summary>Plans and the permission matrix (Admin only); member plans and upgrade requests (Admin, or a Manager with "assign plans").</summary>
[ApiController]
[Authorize(Roles = "Admin,Manager")]
[Route("api/v1/admin")]
[Produces("application/json")]
public class AdminSubscriptionsController(ISubscriptionService subscriptions) : ControllerBase
{
    [HttpGet("plans/catalog")]
    [Authorize(Roles = "Admin")]
    public ActionResult<PlanCatalog> Catalog() => subscriptions.Catalog();

    [HttpGet("plans")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IReadOnlyList<PlanSummary>>> Plans(CancellationToken ct)
        => Ok(await subscriptions.ListPlansAsync(ct));

    [HttpPut("plans/{id:guid}")]
    [Authorize(Roles = "Admin")]
    [Consumes("application/json")]
    public async Task<ActionResult<PlanSummary>> UpdatePlan(Guid id, UpdatePlanRequest request, CancellationToken ct)
        => await subscriptions.UpdatePlanAsync(User.GetUserId(), id, request, ct);

    /// <summary>Makes this the plan every member without an active paid plan gets.</summary>
    [HttpPost("plans/{id:guid}/make-default")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> MakeDefault(Guid id, CancellationToken ct)
    {
        await subscriptions.MakeDefaultAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpGet("members")]
    [RequirePermission(StaffPermissions.AssignPlans)]
    public async Task<ActionResult<IReadOnlyList<AdminMemberItem>>> Members([FromQuery] string? search, CancellationToken ct)
        => Ok(await subscriptions.SearchMembersAsync(search, ct));

    [HttpPut("members/{userId:guid}/subscription")]
    [RequirePermission(StaffPermissions.AssignPlans)]
    [Consumes("application/json")]
    public async Task<ActionResult<AdminMemberItem>> AssignPlan(Guid userId, AssignPlanRequest request, CancellationToken ct)
        => await subscriptions.AssignPlanAsync(User.GetUserId(), userId, request, ct);

    [HttpGet("upgrade-requests")]
    [RequirePermission(StaffPermissions.AssignPlans)]
    public async Task<ActionResult<IReadOnlyList<UpgradeRequestItem>>> Requests([FromQuery] UpgradeRequestStatus? status, CancellationToken ct)
        => Ok(await subscriptions.ListRequestsAsync(status, ct));

    /// <summary>Assigns the requested plan. Without an end date the plan's usual length applies.</summary>
    [HttpPost("upgrade-requests/{id:guid}/approve")]
    [RequirePermission(StaffPermissions.AssignPlans)]
    [Consumes("application/json")]
    public async Task<ActionResult<UpgradeRequestItem>> Approve(Guid id, HandleUpgradeRequest request, CancellationToken ct)
        => await subscriptions.ApproveAsync(User.GetUserId(), id, request, ct);

    [HttpPost("upgrade-requests/{id:guid}/reject")]
    [RequirePermission(StaffPermissions.AssignPlans)]
    [Consumes("application/json")]
    public async Task<ActionResult<UpgradeRequestItem>> Reject(Guid id, HandleUpgradeRequest request, CancellationToken ct)
        => await subscriptions.RejectAsync(User.GetUserId(), id, request, ct);
}
