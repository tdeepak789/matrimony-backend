using Matrimony.Domain.Members;

namespace Matrimony.Domain.Matching;

/// <summary>
/// What a member is looking for. Every criterion is optional: an empty list or a null range means "Any".
/// Used to calculate the match percentage shown on other profiles.
/// </summary>
public class PartnerPreference
{
    public Guid UserId { get; set; }

    public int? AgeMin { get; set; }
    public int? AgeMax { get; set; }
    public int? HeightMinCm { get; set; }
    public int? HeightMaxCm { get; set; }
    public int? IncomeMinLakh { get; set; }
    public int? IncomeMaxLakh { get; set; }

    public List<MaritalStatus> MaritalStatuses { get; set; } = [];
    public List<Guid> MotherTongueIds { get; set; } = [];
    public List<Guid> CasteIds { get; set; } = [];
    public List<Guid> SubCasteIds { get; set; } = [];
    public List<Guid> StarIds { get; set; } = [];
    public List<Guid> RasiIds { get; set; } = [];
    public List<Guid> EducationIds { get; set; } = [];
    public List<Guid> OccupationTypeIds { get; set; } = [];
    public List<Guid> OccupationIds { get; set; } = [];
    public List<Guid> DietIds { get; set; } = [];
    public List<Guid> WorkCountryIds { get; set; } = [];
    public List<Guid> NativeStateIds { get; set; } = [];

    public DateTimeOffset UpdatedAt { get; set; }
}
