namespace Matrimony.Domain.Members;

/// <summary>
/// One uploaded photo. The original upload is not kept: it is re-encoded into two sizes,
/// which also strips camera and location data. The lowest <see cref="SortOrder"/> is the primary photo.
/// </summary>
public class ProfilePhoto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public int SortOrder { get; set; }

    /// <summary>Storage key of the large version (max 1200 px).</summary>
    public string LargeKey { get; set; } = "";

    /// <summary>Storage key of the thumbnail (max 400 px).</summary>
    public string ThumbKey { get; set; } = "";

    public int Width { get; set; }
    public int Height { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
