using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Matrimony.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Matrimony.Infrastructure.Storage;

public sealed class AzureBlobFileStorage : IFileStorage
{
    private readonly BlobContainerClient _container;

    public AzureBlobFileStorage(IOptions<StorageOptions> options)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.AzureConnectionString))
            throw new InvalidOperationException("Storage:AzureConnectionString is required when Storage:Provider is AzureBlob.");
        _container = new BlobContainerClient(o.AzureConnectionString, o.AzureContainer);
    }

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct = default)
    {
        // The container is created private (no public access).
        await _container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct);
        var blob = _container.GetBlobClient(key);
        await blob.UploadAsync(content, new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } }, ct);
    }

    public async Task<StoredFile?> OpenReadAsync(string key, CancellationToken ct = default)
    {
        try
        {
            var blob = _container.GetBlobClient(key);
            var result = await blob.DownloadStreamingAsync(cancellationToken: ct);
            return new StoredFile(result.Value.Content, result.Value.Details.ContentType);
        }
        catch (RequestFailedException e) when (e.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
        => await _container.GetBlobClient(key).DeleteIfExistsAsync(cancellationToken: ct);
}
