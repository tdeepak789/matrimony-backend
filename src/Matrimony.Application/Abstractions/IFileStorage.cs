namespace Matrimony.Application.Abstractions;

/// <summary>
/// Stores private binary files (profile photos). Implementations: local disk (development)
/// and Azure Blob Storage (production), selected by the <c>Storage:Provider</c> setting.
/// Files are never exposed as public static content; reads go through authorised endpoints.
/// </summary>
public interface IFileStorage
{
    /// <summary>Saves the stream under <paramref name="key"/> (for example <c>photos/{userId}/{id}.jpg</c>).</summary>
    Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct = default);

    /// <summary>Opens the stored file, or returns null when it does not exist.</summary>
    Task<StoredFile?> OpenReadAsync(string key, CancellationToken ct = default);

    Task DeleteAsync(string key, CancellationToken ct = default);
}

public sealed record StoredFile(Stream Content, string ContentType);
