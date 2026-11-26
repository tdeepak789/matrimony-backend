using Matrimony.Application.Common;
using Matrimony.Application.Discovery;
using Matrimony.Domain.Matching;
using Matrimony.Application.Subscriptions;
using Matrimony.Domain.Members;
using Matrimony.Domain.Subscriptions;

namespace Matrimony.Infrastructure.Discovery;

/// <summary>A profile with its match score, used to sort search results in the database.</summary>
internal sealed class ScoredProfile
{
    public MemberProfile Profile { get; init; } = null!;
    public int Score { get; init; }
}

/// <summary>
/// Matching rules. Each criterion the member specified counts equally; the match percentage is the share of
/// specified criteria a profile meets. The same rules run in SQL (<see cref="Score"/>, for sorting) and in
/// C# (<see cref="Evaluate"/>, for the "what matches" breakdown); keep the two in step.
/// </summary>
internal static class Matching
{
    private sealed record IdList(List<Guid> Ids);

    /// <summary>Criteria that read a plan-lockable field, so a viewer cannot filter or score on a field they cannot see.</summary>
    private static readonly (string Field, string Label, Func<PartnerCriteria, bool> Used, Func<PartnerCriteria, PartnerCriteria> Clear)[] Gated =
    [
        (ProfileFields.Income, "income", c => c.IncomeMinLakh is not null || c.IncomeMaxLakh is not null, c => c with { IncomeMinLakh = null, IncomeMaxLakh = null }),
        (ProfileFields.Height, "height", c => c.HeightMinCm is not null || c.HeightMaxCm is not null, c => c with { HeightMinCm = null, HeightMaxCm = null }),
        (ProfileFields.Education, "education", c => c.EducationIds is { Count: > 0 }, c => c with { EducationIds = [] }),
        (ProfileFields.OccupationType, "occupation type", c => c.OccupationTypeIds is { Count: > 0 }, c => c with { OccupationTypeIds = [] }),
        (ProfileFields.Occupation, "occupation", c => c.OccupationIds is { Count: > 0 }, c => c with { OccupationIds = [] }),
        (ProfileFields.Diet, "food habit", c => c.DietIds is { Count: > 0 }, c => c with { DietIds = [] }),
        (ProfileFields.WorkPlace, "work place", c => c.WorkCountryIds is { Count: > 0 }, c => c with { WorkCountryIds = [] }),
        (ProfileFields.NativePlace, "native place", c => c.NativeStateIds is { Count: > 0 }, c => c with { NativeStateIds = [] }),
    ];

    /// <summary>Rejects search filters on fields the viewer's plan locks (otherwise values could be inferred).</summary>
    public static void EnsureNoLockedFilters(PartnerCriteria c, EffectivePlan plan)
    {
        var used = Gated.Where(g => plan.IsLocked(g.Field) && g.Used(c)).Select(g => g.Label).ToList();
        if (used.Count > 0)
            throw new AppException("filter_locked", $"Your plan does not include filtering by {string.Join(", ", used)}. Upgrade to use these filters.", 403);
    }

    /// <summary>Drops preference criteria on locked fields, so the match % does not reveal them either.</summary>
    public static PartnerCriteria WithoutLocked(PartnerCriteria c, EffectivePlan plan)
        => Gated.Where(g => plan.IsLocked(g.Field)).Aggregate(c, (acc, g) => g.Clear(acc));

    public static int Age(DateOnly dob, DateOnly today)
    {
        var age = today.Year - dob.Year;
        return dob > today.AddYears(-age) ? age - 1 : age;
    }

    /// <summary>Date-of-birth range for an age range (inclusive). Open ends become the widest dates.</summary>
    public static (DateOnly From, DateOnly To) DobRange(int? ageMin, int? ageMax, DateOnly today)
    {
        var to = ageMin is null ? DateOnly.MaxValue : today.AddYears(-ageMin.Value);
        var from = ageMax is null ? DateOnly.MinValue : today.AddYears(-(ageMax.Value + 1)).AddDays(1);
        return (from, to);
    }

    /// <summary>Cleans criteria: rejects inverted ranges and removes duplicate ids.</summary>
    public static PartnerCriteria Normalize(PartnerCriteria c)
    {
        if (c.AgeMin > c.AgeMax) throw new AppException("invalid_range", "The minimum age is above the maximum age.");
        if (c.HeightMinCm > c.HeightMaxCm) throw new AppException("invalid_range", "The minimum height is above the maximum height.");
        if (c.IncomeMinLakh > c.IncomeMaxLakh) throw new AppException("invalid_range", "The minimum income is above the maximum income.");

        static IReadOnlyList<T> D<T>(IReadOnlyList<T>? list) => list is null ? [] : list.Distinct().ToList();
        return c with
        {
            MaritalStatuses = D(c.MaritalStatuses), MotherTongueIds = D(c.MotherTongueIds), CasteIds = D(c.CasteIds),
            SubCasteIds = D(c.SubCasteIds), StarIds = D(c.StarIds), RasiIds = D(c.RasiIds), EducationIds = D(c.EducationIds),
            OccupationTypeIds = D(c.OccupationTypeIds), OccupationIds = D(c.OccupationIds), DietIds = D(c.DietIds),
            WorkCountryIds = D(c.WorkCountryIds), NativeStateIds = D(c.NativeStateIds),
        };
    }

    public static PartnerCriteria ToCriteria(PartnerPreference? p) => p is null
        ? Normalize(new PartnerCriteria())
        : new PartnerCriteria(
            p.AgeMin, p.AgeMax, p.HeightMinCm, p.HeightMaxCm, p.IncomeMinLakh, p.IncomeMaxLakh,
            p.MaritalStatuses, p.MotherTongueIds, p.CasteIds, p.SubCasteIds, p.StarIds, p.RasiIds, p.EducationIds,
            p.OccupationTypeIds, p.OccupationIds, p.DietIds, p.WorkCountryIds, p.NativeStateIds);

    public static void Apply(PartnerPreference p, PartnerCriteria c)
    {
        p.AgeMin = c.AgeMin; p.AgeMax = c.AgeMax;
        p.HeightMinCm = c.HeightMinCm; p.HeightMaxCm = c.HeightMaxCm;
        p.IncomeMinLakh = c.IncomeMinLakh; p.IncomeMaxLakh = c.IncomeMaxLakh;
        p.MaritalStatuses = [.. c.MaritalStatuses!];
        p.MotherTongueIds = [.. c.MotherTongueIds!];
        p.CasteIds = [.. c.CasteIds!];
        p.SubCasteIds = [.. c.SubCasteIds!];
        p.StarIds = [.. c.StarIds!];
        p.RasiIds = [.. c.RasiIds!];
        p.EducationIds = [.. c.EducationIds!];
        p.OccupationTypeIds = [.. c.OccupationTypeIds!];
        p.OccupationIds = [.. c.OccupationIds!];
        p.DietIds = [.. c.DietIds!];
        p.WorkCountryIds = [.. c.WorkCountryIds!];
        p.NativeStateIds = [.. c.NativeStateIds!];
    }

    /// <summary>Number of criteria the member specified (the denominator of the match percentage).</summary>
    public static int CriteriaCount(PartnerCriteria c) =>
        new[]
        {
            c.AgeMin is not null || c.AgeMax is not null, c.HeightMinCm is not null || c.HeightMaxCm is not null,
            c.IncomeMinLakh is not null || c.IncomeMaxLakh is not null, c.MaritalStatuses!.Count > 0, c.MotherTongueIds!.Count > 0,
            c.CasteIds!.Count > 0, c.SubCasteIds!.Count > 0, c.StarIds!.Count > 0, c.RasiIds!.Count > 0, c.EducationIds!.Count > 0,
            c.OccupationTypeIds!.Count > 0, c.OccupationIds!.Count > 0, c.DietIds!.Count > 0, c.WorkCountryIds!.Count > 0,
            c.NativeStateIds!.Count > 0,
        }.Count(x => x);

    public static int? Percent(int score, int total) => total == 0 ? null : (int)Math.Round(100.0 * score / total);

    /// <summary>Hard filters for search: profiles that fail any specified criterion are left out.</summary>
    public static IQueryable<MemberProfile> Filter(IQueryable<MemberProfile> q, PartnerCriteria c, DateOnly today)
    {
        if (c.AgeMin is not null || c.AgeMax is not null)
        {
            var (from, to) = DobRange(c.AgeMin, c.AgeMax, today);
            q = q.Where(p => p.DateOfBirth >= from && p.DateOfBirth <= to);
        }
        if (c.HeightMinCm is { } hMin) q = q.Where(p => p.HeightCm >= hMin);
        if (c.HeightMaxCm is { } hMax) q = q.Where(p => p.HeightCm <= hMax);
        if (c.IncomeMinLakh is { } iMin) q = q.Where(p => p.AnnualIncomeLakh >= iMin);
        if (c.IncomeMaxLakh is { } iMax) q = q.Where(p => p.AnnualIncomeLakh <= iMax);

        var marital = c.MaritalStatuses!;
        if (marital.Count > 0) q = q.Where(p => p.MaritalStatus != null && marital.Contains(p.MaritalStatus.Value));

        q = In(q, c.MotherTongueIds!, p => p.MotherTongueId);
        q = In(q, c.CasteIds!, p => p.CasteId);
        q = In(q, c.SubCasteIds!, p => p.SubCasteId);
        q = In(q, c.StarIds!, p => p.StarId);
        q = In(q, c.RasiIds!, p => p.RasiId);
        q = In(q, c.EducationIds!, p => p.EducationId);
        q = In(q, c.OccupationTypeIds!, p => p.OccupationTypeId);
        q = In(q, c.OccupationIds!, p => p.OccupationId);
        q = In(q, c.DietIds!, p => p.DietId);
        q = In(q, c.WorkCountryIds!, p => p.WorkCountryId);
        q = In(q, c.NativeStateIds!, p => p.NativeStateId);
        return q;
    }

    private static IQueryable<MemberProfile> In(
        IQueryable<MemberProfile> q, IReadOnlyList<Guid> ids, System.Linq.Expressions.Expression<Func<MemberProfile, Guid?>> key)
    {
        if (ids.Count == 0) return q;
        var list = ids.ToList();
        // p => list.Contains(key(p).Value), built by hand so each field reuses one helper.
        var param = key.Parameters[0];
        var notNull = System.Linq.Expressions.Expression.NotEqual(key.Body, System.Linq.Expressions.Expression.Constant(null, typeof(Guid?)));
        var value = System.Linq.Expressions.Expression.Property(key.Body, nameof(Nullable<Guid>.Value));
        var contains = System.Linq.Expressions.Expression.Call(
            typeof(Enumerable), nameof(Enumerable.Contains), [typeof(Guid)],
            // Member access on a captured object, so EF sends the list as one array parameter instead of inlining it.
            System.Linq.Expressions.Expression.Property(System.Linq.Expressions.Expression.Constant(new IdList(list)), nameof(IdList.Ids)), value);
        var body = System.Linq.Expressions.Expression.AndAlso(notNull, contains);
        return q.Where(System.Linq.Expressions.Expression.Lambda<Func<MemberProfile, bool>>(body, param));
    }

    /// <summary>Adds the match score in SQL so results can be sorted by it before paging.</summary>
    public static IQueryable<ScoredProfile> Score(IQueryable<MemberProfile> q, PartnerCriteria c, DateOnly today)
    {
        var hasAge = c.AgeMin is not null || c.AgeMax is not null;
        var (dobFrom, dobTo) = DobRange(c.AgeMin, c.AgeMax, today);
        var hasHeight = c.HeightMinCm is not null || c.HeightMaxCm is not null;
        var hMin = c.HeightMinCm ?? 0;
        var hMax = c.HeightMaxCm ?? int.MaxValue;
        var hasIncome = c.IncomeMinLakh is not null || c.IncomeMaxLakh is not null;
        var iMin = c.IncomeMinLakh ?? 0;
        var iMax = c.IncomeMaxLakh ?? int.MaxValue;

        var marital = c.MaritalStatuses!.ToList();
        var tongues = c.MotherTongueIds!.ToList();
        var castes = c.CasteIds!.ToList();
        var subCastes = c.SubCasteIds!.ToList();
        var stars = c.StarIds!.ToList();
        var rasis = c.RasiIds!.ToList();
        var educations = c.EducationIds!.ToList();
        var occTypes = c.OccupationTypeIds!.ToList();
        var occupations = c.OccupationIds!.ToList();
        var diets = c.DietIds!.ToList();
        var countries = c.WorkCountryIds!.ToList();
        var states = c.NativeStateIds!.ToList();
        bool hasMarital = marital.Count > 0, hasTongue = tongues.Count > 0, hasCaste = castes.Count > 0, hasSub = subCastes.Count > 0,
            hasStar = stars.Count > 0, hasRasi = rasis.Count > 0, hasEdu = educations.Count > 0, hasOccType = occTypes.Count > 0,
            hasOcc = occupations.Count > 0, hasDiet = diets.Count > 0, hasCountry = countries.Count > 0, hasState = states.Count > 0;

        return q.Select(p => new ScoredProfile
        {
            Profile = p,
            Score =
                (hasAge && p.DateOfBirth >= dobFrom && p.DateOfBirth <= dobTo ? 1 : 0)
                + (hasHeight && p.HeightCm >= hMin && p.HeightCm <= hMax ? 1 : 0)
                + (hasIncome && p.AnnualIncomeLakh >= iMin && p.AnnualIncomeLakh <= iMax ? 1 : 0)
                + (hasMarital && p.MaritalStatus != null && marital.Contains(p.MaritalStatus.Value) ? 1 : 0)
                + (hasTongue && p.MotherTongueId != null && tongues.Contains(p.MotherTongueId.Value) ? 1 : 0)
                + (hasCaste && p.CasteId != null && castes.Contains(p.CasteId.Value) ? 1 : 0)
                + (hasSub && p.SubCasteId != null && subCastes.Contains(p.SubCasteId.Value) ? 1 : 0)
                + (hasStar && p.StarId != null && stars.Contains(p.StarId.Value) ? 1 : 0)
                + (hasRasi && p.RasiId != null && rasis.Contains(p.RasiId.Value) ? 1 : 0)
                + (hasEdu && p.EducationId != null && educations.Contains(p.EducationId.Value) ? 1 : 0)
                + (hasOccType && p.OccupationTypeId != null && occTypes.Contains(p.OccupationTypeId.Value) ? 1 : 0)
                + (hasOcc && p.OccupationId != null && occupations.Contains(p.OccupationId.Value) ? 1 : 0)
                + (hasDiet && p.DietId != null && diets.Contains(p.DietId.Value) ? 1 : 0)
                + (hasCountry && p.WorkCountryId != null && countries.Contains(p.WorkCountryId.Value) ? 1 : 0)
                + (hasState && p.NativeStateId != null && states.Contains(p.NativeStateId.Value) ? 1 : 0),
        });
    }

    /// <summary>The per-criterion breakdown shown on a profile. Only criteria the viewer specified are listed.</summary>
    public static IReadOnlyList<MatchItem> Evaluate(PartnerCriteria c, MemberProfile p, DateOnly today)
    {
        var items = new List<MatchItem>();
        void Add(string label, bool specified, bool matched)
        {
            if (specified) items.Add(new MatchItem(label, matched));
        }
        static bool In(IReadOnlyList<Guid> ids, Guid? v) => v is not null && ids.Contains(v.Value);

        var (dobFrom, dobTo) = DobRange(c.AgeMin, c.AgeMax, today);
        Add("Age", c.AgeMin is not null || c.AgeMax is not null, p.DateOfBirth >= dobFrom && p.DateOfBirth <= dobTo);
        Add("Height", c.HeightMinCm is not null || c.HeightMaxCm is not null,
            p.HeightCm >= (c.HeightMinCm ?? 0) && p.HeightCm <= (c.HeightMaxCm ?? int.MaxValue));
        Add("Marital status", c.MaritalStatuses!.Count > 0, p.MaritalStatus is { } m && c.MaritalStatuses.Contains(m));
        Add("Mother tongue", c.MotherTongueIds!.Count > 0, In(c.MotherTongueIds, p.MotherTongueId));
        Add("Caste", c.CasteIds!.Count > 0, In(c.CasteIds, p.CasteId));
        Add("Sub-caste", c.SubCasteIds!.Count > 0, In(c.SubCasteIds, p.SubCasteId));
        Add("Star", c.StarIds!.Count > 0, In(c.StarIds, p.StarId));
        Add("Rasi", c.RasiIds!.Count > 0, In(c.RasiIds, p.RasiId));
        Add("Education", c.EducationIds!.Count > 0, In(c.EducationIds, p.EducationId));
        Add("Occupation type", c.OccupationTypeIds!.Count > 0, In(c.OccupationTypeIds, p.OccupationTypeId));
        Add("Occupation", c.OccupationIds!.Count > 0, In(c.OccupationIds, p.OccupationId));
        Add("Income", c.IncomeMinLakh is not null || c.IncomeMaxLakh is not null,
            p.AnnualIncomeLakh >= (c.IncomeMinLakh ?? 0) && p.AnnualIncomeLakh <= (c.IncomeMaxLakh ?? int.MaxValue));
        Add("Food habit", c.DietIds!.Count > 0, In(c.DietIds, p.DietId));
        Add("Works in", c.WorkCountryIds!.Count > 0, In(c.WorkCountryIds, p.WorkCountryId));
        Add("Native state", c.NativeStateIds!.Count > 0, In(c.NativeStateIds, p.NativeStateId));
        return items;
    }
}
