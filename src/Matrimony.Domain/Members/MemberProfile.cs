namespace Matrimony.Domain.Members;

/// <summary>
/// A member's matrimony profile. The row is created at registration with only <see cref="CreatedFor"/>;
/// the rest is filled in afterwards. Every list value points at a metadata option by id.
/// </summary>
public class MemberProfile
{
    /// <summary>Same value as the owning user's id.</summary>
    public Guid UserId { get; set; }

    public ProfileCreatedFor CreatedFor { get; set; }

    // ---- basics ----
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public Gender? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public TimeOnly? TimeOfBirth { get; set; }
    public MaritalStatus? MaritalStatus { get; set; }
    public Guid? MotherTongueId { get; set; }
    public int? HeightCm { get; set; }

    // ---- Hindu tradition ----
    public Guid? CasteId { get; set; }
    public Guid? SubCasteId { get; set; }
    public string? Gothram { get; set; }
    public Guid? StarId { get; set; }
    public Guid? RasiId { get; set; }

    // ---- career ----
    public Guid? EducationId { get; set; }
    public Guid? OccupationTypeId { get; set; }
    public Guid? OccupationId { get; set; }

    /// <summary>Annual income in lakh rupees. Optional; shown as "not shared" when empty.</summary>
    public int? AnnualIncomeLakh { get; set; }

    // ---- native place (India) ----
    public Guid? NativeStateId { get; set; }
    public Guid? NativeCityId { get; set; }
    public Guid? NativeTownId { get; set; }

    // ---- work place ----
    public Guid? WorkCountryId { get; set; }
    public Guid? WorkStateId { get; set; }
    public Guid? WorkCityId { get; set; }
    public Guid? WorkTownId { get; set; }

    /// <summary>City typed by the member when working outside India (no managed city list there).</summary>
    public string? WorkCityText { get; set; }

    // ---- about ----
    public Guid? DietId { get; set; }
    public string? About { get; set; }

    public PhotoVisibility PhotoVisibility { get; set; } = PhotoVisibility.AcceptedOnly;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool BasicsCompleted =>
        !string.IsNullOrWhiteSpace(FirstName) && !string.IsNullOrWhiteSpace(LastName) && Gender is not null &&
        DateOfBirth is not null && MaritalStatus is not null && MotherTongueId is not null && HeightCm is not null;

    /// <summary>
    /// Tradition details still missing. A profile is visible to other members only when this is empty.
    /// Sub-caste is required only when the chosen caste has sub-castes (<paramref name="casteHasSubCastes"/>).
    /// </summary>
    public IReadOnlyList<string> MissingTradition(bool casteHasSubCastes)
    {
        var missing = new List<string>();
        if (CasteId is null) missing.Add("caste");
        if (casteHasSubCastes && SubCasteId is null) missing.Add("sub-caste");
        if (string.IsNullOrWhiteSpace(Gothram)) missing.Add("gothram");
        if (StarId is null) missing.Add("star");
        if (RasiId is null) missing.Add("rasi");
        return missing;
    }
}

/// <summary>Who may see the member's photos. Enforced by the discovery and photo endpoints.</summary>
public enum PhotoVisibility
{
    AllMembers = 1,
    AcceptedOnly = 2,

    /// <summary>Members this member has sent an interest to, plus accepted partners.</summary>
    InterestSent = 3,
}
