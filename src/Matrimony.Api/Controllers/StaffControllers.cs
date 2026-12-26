using System.Security.Claims;
using Matrimony.Api.Infrastructure;
using Matrimony.Application.Staff;
using Matrimony.Domain.Members;
using Matrimony.Domain.Social;
using Matrimony.Domain.Staff;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Matrimony.Api.Controllers;

public sealed record StaffMe(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);

/// <summary>What the signed-in staff member may do (the web app uses it to show only the tabs they can open).</summary>
[ApiController]
[Authorize(Roles = "Admin,Manager")]
[Route("api/v1/staff")]
[Produces("application/json")]
public class StaffMeController(IPermissionService permissions) : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<StaffMe>> Me(CancellationToken ct)
    {
        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        return new StaffMe(roles, await permissions.MineAsync(roles, ct));
    }
}

/// <summary>Site Admin only: Manager permissions, staff accounts and the audit log.</summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin")]
[Produces("application/json")]
public class AdminStaffController(IPermissionService permissions, IStaffAccountService staff, IAuditQueryService audit) : ControllerBase
{
    [HttpGet("permissions")]
    public async Task<ActionResult<IReadOnlyList<PermissionItem>>> Permissions(CancellationToken ct)
        => Ok(await permissions.ListAsync(ct));

    /// <summary>Sets exactly which permissions Managers have (the keys listed are on, all others are off).</summary>
    [HttpPut("permissions")]
    [Consumes("application/json")]
    public async Task<ActionResult<IReadOnlyList<PermissionItem>>> UpdatePermissions(UpdatePermissionsRequest request, CancellationToken ct)
        => Ok(await permissions.UpdateAsync(User.GetUserId(), request, ct));

    [HttpGet("staff")]
    public async Task<ActionResult<IReadOnlyList<StaffMember>>> Staff(CancellationToken ct) => Ok(await staff.ListAsync(ct));

    [HttpPost("staff/managers")]
    [Consumes("application/json")]
    public async Task<ActionResult<StaffMember>> CreateManager(CreateManagerRequest request, CancellationToken ct)
        => await staff.CreateManagerAsync(User.GetUserId(), request, ct);

    [HttpPost("staff/{userId:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid userId, CancellationToken ct)
    {
        await staff.SetSuspendedAsync(User.GetUserId(), userId, true, ct);
        return NoContent();
    }

    [HttpPost("staff/{userId:guid}/restore")]
    public async Task<IActionResult> Restore(Guid userId, CancellationToken ct)
    {
        await staff.SetSuspendedAsync(User.GetUserId(), userId, false, ct);
        return NoContent();
    }

    [HttpGet("audit")]
    public async Task<ActionResult<AuditPage>> Audit(
        [FromQuery] string? action, [FromQuery] Guid? actorId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        => await audit.SearchAsync(action, actorId, from, to, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
}

/// <summary>Staff view of members. Needs the "view full profiles" permission (Managers) for everything except suspend/biodata.</summary>
[ApiController]
[Authorize(Roles = "Admin,Manager")]
[Route("api/v1/admin/directory")]
[Produces("application/json")]
public class AdminDirectoryController(IDirectoryService directory, IBiodataService biodata) : ControllerBase
{
    [HttpGet]
    [RequirePermission(StaffPermissions.ViewFullProfiles)]
    public async Task<ActionResult<DirectoryPage>> Search(
        [FromQuery] string? search, [FromQuery] Gender? gender, [FromQuery] Guid? casteId, [FromQuery] Guid? planId,
        [FromQuery] bool? active, [FromQuery] bool? profileVisible, [FromQuery] DateOnly? joinedFrom, [FromQuery] DateOnly? joinedTo,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => await directory.SearchAsync(search, gender, casteId, planId, active, profileVisible, joinedFrom, joinedTo,
            Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);

    [HttpGet("{userId:guid}")]
    [RequirePermission(StaffPermissions.ViewFullProfiles)]
    public async Task<ActionResult<DirectoryDetail>> Get(Guid userId, CancellationToken ct) => await directory.GetAsync(userId, ct);

    [HttpPost("{userId:guid}/suspend")]
    [RequirePermission(StaffPermissions.DeactivateMembers)]
    [Consumes("application/json")]
    public async Task<IActionResult> Suspend(Guid userId, SuspendRequest request, CancellationToken ct)
    {
        await directory.SuspendAsync(User.GetUserId(), userId, request.Reason, ct);
        return NoContent();
    }

    [HttpPost("{userId:guid}/reactivate")]
    [RequirePermission(StaffPermissions.DeactivateMembers)]
    public async Task<IActionResult> Reactivate(Guid userId, CancellationToken ct)
    {
        await directory.ReactivateAsync(User.GetUserId(), userId, ct);
        return NoContent();
    }

    /// <summary>Data for the member's biodata card (no contact details, no date of birth). The download is audit-logged.</summary>
    [HttpGet("{userId:guid}/biodata")]
    [RequirePermission(StaffPermissions.DownloadBiodata)]
    public async Task<ActionResult<BiodataResponse>> Biodata(Guid userId, CancellationToken ct)
        => await biodata.ForStaffAsync(User.GetUserId(), userId, ct);
}

[ApiController]
[Authorize(Roles = "Admin,Manager")]
[RequirePermission(StaffPermissions.ReviewReports)]
[Route("api/v1/admin/reports")]
[Produces("application/json")]
public class AdminReportsController(IReportService reports) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReportListItem>>> List([FromQuery] ReportStatus? status, CancellationToken ct)
        => Ok(await reports.ListAsync(status, ct));

    [HttpPost("{id:guid}/review")]
    [Consumes("application/json")]
    public async Task<ActionResult<ReportListItem>> Review(Guid id, ReviewReportRequest request, CancellationToken ct)
        => await reports.ReviewAsync(User.GetUserId(), id, request, ct);
}

/// <summary>A member's own biodata card data.</summary>
[ApiController]
[Authorize]
[Route("api/v1/me/biodata")]
[Produces("application/json")]
public class MyBiodataController(IBiodataService biodata) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BiodataResponse>> Get(CancellationToken ct) => await biodata.ForMemberAsync(User.GetUserId(), ct);
}
