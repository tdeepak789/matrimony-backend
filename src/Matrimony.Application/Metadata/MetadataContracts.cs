using System.ComponentModel.DataAnnotations;
using Matrimony.Domain.Metadata;

namespace Matrimony.Application.Metadata;

public sealed record MetadataItem(Guid Id, string Name, string? Code);

public sealed record CasteItem(Guid Id, string Name, IReadOnlyList<MetadataItem> SubCastes);

/// <summary>Every short list the app needs, in one cached response. Locations below country level are fetched on demand.</summary>
public sealed record MetadataBundle(
    IReadOnlyList<MetadataItem> Religions,
    IReadOnlyList<CasteItem> Castes,
    IReadOnlyList<MetadataItem> MotherTongues,
    IReadOnlyList<MetadataItem> Educations,
    IReadOnlyList<MetadataItem> OccupationTypes,
    IReadOnlyList<MetadataItem> Occupations,
    IReadOnlyList<MetadataItem> Diets,
    IReadOnlyList<MetadataItem> Stars,
    IReadOnlyList<MetadataItem> Rasis,
    IReadOnlyList<MetadataItem> Countries);

/// <summary>Admin view of a list value, with how often it is used so deletes can be blocked safely.</summary>
public sealed record AdminMetadataItem(
    Guid Id,
    MetadataCategory Category,
    string Name,
    string? Code,
    Guid? ParentId,
    int DisplayOrder,
    bool IsActive,
    int ChildCount,
    int UsageCount);

public sealed record CreateMetadataRequest(
    MetadataCategory Category,
    [Required, StringLength(80, MinimumLength = 1)] string Name,
    [StringLength(10)] string? Code,
    Guid? ParentId);

public sealed record UpdateMetadataRequest(
    [Required, StringLength(80, MinimumLength = 1)] string Name,
    [StringLength(10)] string? Code,
    int DisplayOrder,
    bool IsActive);

public interface IMetadataService
{
    Task<MetadataBundle> GetBundleAsync(CancellationToken ct);
    Task<IReadOnlyList<MetadataItem>> GetOptionsAsync(MetadataCategory category, Guid? parentId, string? search, CancellationToken ct);

    Task<IReadOnlyList<AdminMetadataItem>> AdminListAsync(MetadataCategory category, Guid? parentId, string? search, CancellationToken ct);
    Task<AdminMetadataItem> CreateAsync(Guid actorUserId, CreateMetadataRequest request, CancellationToken ct);
    Task<AdminMetadataItem> UpdateAsync(Guid actorUserId, Guid id, UpdateMetadataRequest request, CancellationToken ct);
    Task DeleteAsync(Guid actorUserId, Guid id, CancellationToken ct);
}
