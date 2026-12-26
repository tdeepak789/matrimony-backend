using Matrimony.Api.Infrastructure;
using Matrimony.Application.Metadata;
using Matrimony.Domain.Metadata;
using Matrimony.Domain.Staff;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Matrimony.Api.Controllers;

/// <summary>
/// Site Admin management of the dropdown lists (castes, sub-castes, locations, ...).
/// Managers get access once the Manager permission panel exists (support and admin slice).
/// </summary>
[ApiController]
[Authorize(Roles = "Admin,Manager")]
[RequirePermission(StaffPermissions.ManageLists)]
[Route("api/v1/admin/metadata")]
[Produces("application/json")]
[Consumes("application/json")]
public class AdminMetadataController(IMetadataService metadata) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminMetadataItem>>> List(
        [FromQuery] MetadataCategory category, [FromQuery] Guid? parentId, [FromQuery] string? search, CancellationToken ct)
        => Ok(await metadata.AdminListAsync(category, parentId, search, ct));

    [HttpPost]
    public async Task<ActionResult<AdminMetadataItem>> Create(CreateMetadataRequest request, CancellationToken ct)
        => await metadata.CreateAsync(User.GetUserId(), request, ct);

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AdminMetadataItem>> Update(Guid id, UpdateMetadataRequest request, CancellationToken ct)
        => await metadata.UpdateAsync(User.GetUserId(), id, request, ct);

    /// <summary>Deletes an unused value. Blocked while profiles use it or values sit under it.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await metadata.DeleteAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}
