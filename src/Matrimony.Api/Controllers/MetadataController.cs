using Matrimony.Application.Metadata;
using Matrimony.Domain.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace Matrimony.Api.Controllers;

/// <summary>Public, read-only dropdown lists. Non-sensitive and cached.</summary>
[ApiController]
[Route("api/v1/metadata")]
[Produces("application/json")]
public class MetadataController(IMetadataService metadata) : ControllerBase
{
    /// <summary>All short lists in one response (castes include their sub-castes).</summary>
    [HttpGet]
    [ResponseCache(Duration = 300)]
    public async Task<ActionResult<MetadataBundle>> GetBundle(CancellationToken ct)
        => await metadata.GetBundleAsync(ct);

    /// <summary>Values of one list, optionally under a parent (for example the cities of a state) and filtered by name.</summary>
    [HttpGet("options")]
    public async Task<ActionResult<IReadOnlyList<MetadataItem>>> GetOptions(
        [FromQuery] MetadataCategory category, [FromQuery] Guid? parentId, [FromQuery] string? search, CancellationToken ct)
        => Ok(await metadata.GetOptionsAsync(category, parentId, search, ct));
}
