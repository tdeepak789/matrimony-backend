using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Matrimony.Application.Abstractions;
using Matrimony.Application.Common;
using Matrimony.Application.Profiles;
using Matrimony.Domain.Members;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace Matrimony.Infrastructure.Profiles;

public sealed class PhotoOptions
{
    public const string SectionName = "Photos";

    /// <summary>Key that signs photo URLs (HMAC-SHA256). At least 32 characters; keep secret.</summary>
    public string UrlSigningKey { get; set; } = "";

    public int MaxPhotos { get; set; } = 6;
    public long MaxBytes { get; set; } = 10 * 1024 * 1024;
}

/// <summary>
/// Stores member photos. Uploads are decoded (so only real images are accepted), turned upright, resized to
/// two sizes and re-encoded as JPEG, which also drops camera and GPS metadata. Photos are served only
/// through signed, short-lived URLs so nobody can guess or hot-link them.
/// </summary>
public sealed class PhotoService(AppDbContext db, IFileStorage storage, IOptions<PhotoOptions> options, TimeProvider time) : IPhotoService
{
    private const int LargeMax = 1200;
    private const int ThumbMax = 400;
    private const long MaxPixels = 40_000_000; // guards against "decompression bomb" images

    private readonly PhotoOptions _o = options.Value;

    public async Task<IReadOnlyList<PhotoResponse>> ListMineAsync(Guid userId, CancellationToken ct)
    {
        var photos = await db.ProfilePhotos.AsNoTracking().Where(p => p.UserId == userId).OrderBy(p => p.SortOrder).ToListAsync(ct);
        return photos.Select((p, i) => ToResponse(p, i == 0)).ToList();
    }

    /// <summary>
    /// Signed photo links for other members' photos, keyed by owner. Callers must have checked photo privacy:
    /// a signed link is the permission to see the file.
    /// </summary>
    public async Task<Dictionary<Guid, List<Application.Discovery.ProfilePhotoUrl>>> UrlsForAsync(
        IReadOnlyCollection<Guid> userIds, bool allPhotos, CancellationToken ct)
    {
        var rows = await db.ProfilePhotos.AsNoTracking()
            .Where(p => userIds.Contains(p.UserId) && (allPhotos || p.SortOrder == 0))
            .OrderBy(p => p.UserId).ThenBy(p => p.SortOrder)
            .Select(p => new { p.Id, p.UserId })
            .ToListAsync(ct);
        return rows.GroupBy(r => r.UserId).ToDictionary(
            g => g.Key,
            g => g.Select(r => new Application.Discovery.ProfilePhotoUrl(r.Id, Url(r.Id, PhotoSize.Thumb), Url(r.Id, PhotoSize.Large))).ToList());
    }

    public async Task<PhotoResponse> UploadAsync(Guid userId, Stream content, long length, CancellationToken ct)
    {
        if (length <= 0) throw new AppException("photo_empty", "Choose a photo to upload.");
        if (length > _o.MaxBytes) throw new AppException("photo_too_large", $"Photos must be {_o.MaxBytes / 1024 / 1024} MB or smaller.");

        var count = await db.ProfilePhotos.CountAsync(p => p.UserId == userId, ct);
        if (count >= _o.MaxPhotos) throw new AppException("photo_limit", $"You can add up to {_o.MaxPhotos} photos. Remove one first.");

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        var (large, thumb, width, height) = Process(buffer);

        var id = Guid.CreateVersion7();
        var photo = new ProfilePhoto
        {
            Id = id,
            UserId = userId,
            SortOrder = count == 0 ? 0 : await db.ProfilePhotos.Where(p => p.UserId == userId).MaxAsync(p => p.SortOrder, ct) + 1,
            LargeKey = $"photos/{userId:N}/{id:N}-l.jpg",
            ThumbKey = $"photos/{userId:N}/{id:N}-t.jpg",
            Width = width,
            Height = height,
            CreatedAt = time.GetUtcNow(),
        };

        await storage.SaveAsync(photo.LargeKey, new MemoryStream(large), "image/jpeg", ct);
        await storage.SaveAsync(photo.ThumbKey, new MemoryStream(thumb), "image/jpeg", ct);
        db.ProfilePhotos.Add(photo);
        await db.SaveChangesAsync(ct);
        return ToResponse(photo, count == 0);
    }

    public async Task<IReadOnlyList<PhotoResponse>> ReorderAsync(Guid userId, ReorderPhotosRequest request, CancellationToken ct)
    {
        var photos = await db.ProfilePhotos.Where(p => p.UserId == userId).ToListAsync(ct);
        if (request.PhotoIds.Count != photos.Count || request.PhotoIds.Distinct().Count() != photos.Count
            || request.PhotoIds.Any(id => photos.All(p => p.Id != id)))
            throw new AppException("invalid_order", "The photo list has changed. Refresh and try again.", 409);

        for (var i = 0; i < request.PhotoIds.Count; i++)
            photos.Single(p => p.Id == request.PhotoIds[i]).SortOrder = i;
        await db.SaveChangesAsync(ct);
        return await ListMineAsync(userId, ct);
    }

    public async Task DeleteAsync(Guid userId, Guid photoId, CancellationToken ct)
    {
        var photo = await db.ProfilePhotos.FirstOrDefaultAsync(p => p.Id == photoId && p.UserId == userId, ct)
            ?? throw new AppException("not_found", "Photo not found.", 404);
        db.ProfilePhotos.Remove(photo);
        await db.SaveChangesAsync(ct);
        await storage.DeleteAsync(photo.LargeKey, ct);
        await storage.DeleteAsync(photo.ThumbKey, ct);

        // Close the gap so the next photo becomes primary.
        var rest = await db.ProfilePhotos.Where(p => p.UserId == userId).OrderBy(p => p.SortOrder).ToListAsync(ct);
        for (var i = 0; i < rest.Count; i++) rest[i].SortOrder = i;
        await db.SaveChangesAsync(ct);
    }

    public async Task<PhotoContent?> OpenSignedAsync(Guid photoId, PhotoSize size, long expires, string signature, CancellationToken ct)
    {
        if (expires < time.GetUtcNow().ToUnixTimeSeconds()) return null;
        var expected = Sign(photoId, size, expires);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(signature ?? ""))) return null;

        var photo = await db.ProfilePhotos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == photoId, ct);
        if (photo is null) return null;
        var file = await storage.OpenReadAsync(size == PhotoSize.Thumb ? photo.ThumbKey : photo.LargeKey, ct);
        return file is null ? null : new PhotoContent(file.Content, file.ContentType);
    }

    // ---------- signing ----------

    /// <summary>
    /// Relative URL, valid until the end of the next full hour. Rounding keeps the URL stable for a while,
    /// so browsers can cache the image instead of downloading it on every page.
    /// </summary>
    private string Url(Guid id, PhotoSize size)
    {
        var now = time.GetUtcNow().ToUnixTimeSeconds();
        var expires = (now / 3600 + 2) * 3600;
        var sizeName = size == PhotoSize.Thumb ? "thumb" : "large";
        return $"/api/v1/photos/{id}/{sizeName}?exp={expires.ToString(CultureInfo.InvariantCulture)}&sig={Sign(id, size, expires)}";
    }

    private string Sign(Guid id, PhotoSize size, long expires)
    {
        var data = Encoding.UTF8.GetBytes($"{id:N}:{(int)size}:{expires}");
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(_o.UrlSigningKey), data);
        return Convert.ToBase64String(mac).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private PhotoResponse ToResponse(ProfilePhoto p, bool primary)
        => new(p.Id, p.SortOrder, primary, Url(p.Id, PhotoSize.Thumb), Url(p.Id, PhotoSize.Large), p.Width, p.Height);

    // ---------- image processing ----------

    private static (byte[] Large, byte[] Thumb, int Width, int Height) Process(Stream input)
    {
        using var codec = SKCodec.Create(input)
            ?? throw new AppException("photo_invalid", "That file is not a photo we can read. Upload a JPG, PNG or WebP image.");
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            throw new AppException("photo_invalid", "Upload a JPG, PNG or WebP image.");
        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
            throw new AppException("photo_invalid", "That photo is too large in pixels. Please upload a smaller one.");

        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(info);
        if (codec.GetPixels(info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            throw new AppException("photo_invalid", "That photo could not be read. Try another file.");

        using var upright = Orient(decoded, codec.EncodedOrigin);
        var large = Encode(upright, LargeMax, out var w, out var h);
        var thumb = Encode(upright, ThumbMax, out _, out _);
        return (large, thumb, w, h);
    }

    /// <summary>Applies the camera's rotation flag, because the flag itself is dropped on re-encoding.</summary>
    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var (degrees, swap) = origin switch
        {
            SKEncodedOrigin.RightTop => (90, true),
            SKEncodedOrigin.BottomRight => (180, false),
            SKEncodedOrigin.LeftBottom => (270, true),
            _ => (0, false),
        };
        if (degrees == 0) return source.Copy();

        var rotated = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height);
        using var canvas = new SKCanvas(rotated);
        canvas.Translate(rotated.Width / 2f, rotated.Height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        return rotated;
    }

    private static byte[] Encode(SKBitmap source, int max, out int width, out int height)
    {
        var scale = Math.Min(1.0, (double)max / Math.Max(source.Width, source.Height));
        width = Math.Max(1, (int)Math.Round(source.Width * scale));
        height = Math.Max(1, (int)Math.Round(source.Height * scale));

        using var resized = scale < 1.0
            ? source.Resize(new SKImageInfo(width, height), new SKSamplingOptions(SKCubicResampler.Mitchell))
            : source.Copy();
        using var image = SKImage.FromBitmap(resized);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 82);
        return data.ToArray();
    }
}
