namespace Matrimony.Domain.Members;

/// <summary>
/// A member's matrimony profile. The row is created at registration with only <see cref="CreatedFor"/>;
/// the basics are filled in afterwards. Tradition, career and place details arrive in later slices.
/// </summary>
public class MemberProfile
{
    /// <summary>Same value as the owning user's id.</summary>
    public Guid UserId { get; set; }

    public ProfileCreatedFor CreatedFor { get; set; }

    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public Gender? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public TimeOnly? TimeOfBirth { get; set; }
    public MaritalStatus? MaritalStatus { get; set; }
    /// <summary>Points at a <c>MotherTongue</c> metadata option.</summary>
    public Guid? MotherTongueId { get; set; }
    public int? HeightCm { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool BasicsCompleted =>
        !string.IsNullOrWhiteSpace(FirstName) && !string.IsNullOrWhiteSpace(LastName) && Gender is not null &&
        DateOfBirth is not null && MaritalStatus is not null && MotherTongueId is not null && HeightCm is not null;
}
