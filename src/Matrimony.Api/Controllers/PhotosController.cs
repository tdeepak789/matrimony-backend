using Matrimony.Api.Infrastructure;
using Matrimony.Application.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Matrimony.Api.Controllers;

/// <summary>The signed-in member's own photos.</summary>
[ApiController]
[Authorize]
[Route("api/v1/me/photos")]
[Produces("application/json")]
public class MyPhotosController(IPhotoService photos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PhotoResponse>>> List(CancellationToken ct)
        => Ok(await photos.ListMineAsync(User.GetUserId(), ct));

    /// <summary>Uploads one photo (JPG, PNG or WebP, up to 10 MB). The first photo becomes the primary one.</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 11 * 1024 * 1024)]
    public async Task<ActionResult<PhotoResponse>> Upload(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await photos.UploadAsync(User.GetUserId(), stream, file.Length, ct);
    }

    /// <summary>Saves a new order. The first id becomes the primary photo.</summary>
    [HttpPut("order")]
    [Consumes("application/json")]
    public async Task<ActionResult<IReadOnlyList<PhotoResponse>>> Reorder(ReorderPhotosRequest request, CancellationToken ct)
        => Ok(await photos.ReorderAsync(User.GetUserId(), request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await photos.DeleteAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}

/// <summary>
/// Serves photo files for signed links handed out by authorised endpoints. Browsers cannot attach the
/// bearer token to an image request, so the short-lived signature is the permission.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/photos")]
public class PhotoFilesController(IPhotoService photos) : ControllerBase
{
    [HttpGet("{id:guid}/{size}")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> Get(Guid id, string size, [FromQuery] long exp, [FromQuery] string sig, CancellationToken ct)
    {
        var photoSize = size switch { "thumb" => PhotoSize.Thumb, "large" => PhotoSize.Large, _ => (PhotoSize?)null };
        if (photoSize is null) return NotFound();

        var file = await photos.OpenSignedAsync(id, photoSize.Value, exp, sig, ct);
        if (file is null) return NotFound();

        Response.Headers.CacheControl = "private, max-age=3600";
        return File(file.Content, file.ContentType);
    }
}
