namespace Matrimony.Domain.Metadata;

public enum MetadataCategory
{
    Religion = 1, Caste = 2, SubCaste = 3, MotherTongue = 4, Education = 5, OccupationType = 6, Occupation = 7,
    Diet = 8, Star = 9, Rasi = 10, Country = 11, State = 12, City = 13, Town = 14,
}

/// <summary>
/// One value in a managed dropdown list. Hierarchical lists use <see cref="ParentId"/>:
/// Caste &gt; SubCaste and Country &gt; State &gt; City &gt; Town.
/// </summary>
public class MetadataOption
{
    public Guid Id { get; set; }
    public MetadataCategory Category { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Upper-case copy of <see cref="Name"/> used for the case-insensitive uniqueness rule.</summary>
    public string NormalizedName { get; set; } = "";

    /// <summary>Optional short code, for example ISO country or state code.</summary>
    public string? Code { get; set; }
    public Guid? ParentId { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

public static class MetadataHierarchy
{
    /// <summary>The category a value of <paramref name="category"/> must sit under, or null for top-level lists.</summary>
    public static MetadataCategory? ParentOf(MetadataCategory category) => category switch
    {
        MetadataCategory.SubCaste => MetadataCategory.Caste,
        MetadataCategory.State => MetadataCategory.Country,
        MetadataCategory.City => MetadataCategory.State,
        MetadataCategory.Town => MetadataCategory.City,
        _ => null,
    };

    public static MetadataCategory? ChildOf(MetadataCategory category) => category switch
    {
        MetadataCategory.Caste => MetadataCategory.SubCaste,
        MetadataCategory.Country => MetadataCategory.State,
        MetadataCategory.State => MetadataCategory.City,
        MetadataCategory.City => MetadataCategory.Town,
        _ => null,
    };

    /// <summary>Lists fixed by the business rules (Hindu only); admins cannot change them.</summary>
    public static bool IsLocked(MetadataCategory category) => category is MetadataCategory.Religion;
}
