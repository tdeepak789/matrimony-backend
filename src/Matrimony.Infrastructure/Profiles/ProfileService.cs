using Matrimony.Application.Common;
using Matrimony.Application.Profiles;
using Matrimony.Domain.Audit;
using Matrimony.Domain.Members;
using Matrimony.Domain.Metadata;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Profiles;

public sealed class ProfileService(AppDbContext db, TimeProvider time) : IProfileService
{
    public async Task<MyProfileResponse> GetAsync(Guid userId, CancellationToken ct)
        => await ToResponseAsync(await LoadAsync(userId, ct), ct);

    public async Task<MyProfileResponse> UpdateBasicsAsync(Guid userId, UpdateBasicsRequest request, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        if (request.DateOfBirth > today.AddYears(-18))
            throw new AppException("underage", "Members must be at least 18 years old.");
        if (request.DateOfBirth < today.AddYears(-100))
            throw new AppException("invalid_dob", "Enter a valid date of birth.");

        var options = await LoadOptionsAsync([request.MotherTongueId], ct);
        Require(options, request.MotherTongueId, MetadataCategory.MotherTongue, "mother tongue");

        var p = await LoadAsync(userId, ct);
        // Date of birth is set once; later changes go through a support request (identity check).
        if (p.DateOfBirth is not null && p.DateOfBirth != request.DateOfBirth)
            throw new AppException("dob_locked", "Your date of birth cannot be changed here. Please raise a support request.");
        p.FirstName = request.FirstName.Trim();
        p.LastName = request.LastName.Trim();
        p.Gender = request.Gender;
        p.DateOfBirth = request.DateOfBirth;
        p.TimeOfBirth = request.TimeOfBirth;
        p.MaritalStatus = request.MaritalStatus;
        p.MotherTongueId = request.MotherTongueId;
        p.HeightCm = request.HeightCm;
        p.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await ToResponseAsync(p, ct);
    }

    public async Task<MyProfileResponse> UpdateDetailsAsync(Guid userId, UpdateDetailsRequest r, CancellationToken ct)
    {
        Guid?[] ids =
        [
            r.CasteId, r.SubCasteId, r.StarId, r.RasiId, r.EducationId, r.OccupationTypeId, r.OccupationId,
            r.NativeStateId, r.NativeCityId, r.NativeTownId, r.WorkCountryId, r.WorkStateId, r.WorkCityId, r.WorkTownId, r.DietId,
        ];
        var options = await LoadOptionsAsync(ids.Where(i => i is not null).Select(i => i!.Value).ToList(), ct);

        // Each value must exist, be visible and come from the right list; children must sit under the chosen parent.
        Require(options, r.CasteId, MetadataCategory.Caste, "caste");
        Require(options, r.SubCasteId, MetadataCategory.SubCaste, "sub-caste", r.CasteId);
        Require(options, r.StarId, MetadataCategory.Star, "star");
        Require(options, r.RasiId, MetadataCategory.Rasi, "rasi");
        Require(options, r.EducationId, MetadataCategory.Education, "education");
        Require(options, r.OccupationTypeId, MetadataCategory.OccupationType, "occupation type");
        Require(options, r.OccupationId, MetadataCategory.Occupation, "occupation");
        Require(options, r.DietId, MetadataCategory.Diet, "food habit");

        var india = await db.MetadataOptions.AsNoTracking()
            .Where(o => o.Category == MetadataCategory.Country && o.Code == "IN").Select(o => o.Id).FirstOrDefaultAsync(ct);
        Require(options, r.NativeStateId, MetadataCategory.State, "native state", india);
        Require(options, r.NativeCityId, MetadataCategory.City, "native city", r.NativeStateId);
        Require(options, r.NativeTownId, MetadataCategory.Town, "native town", r.NativeCityId);

        Require(options, r.WorkCountryId, MetadataCategory.Country, "work country");
        var worksInIndia = r.WorkCountryId == india;
        if (worksInIndia)
        {
            Require(options, r.WorkStateId, MetadataCategory.State, "work state", india);
            Require(options, r.WorkCityId, MetadataCategory.City, "work city", r.WorkStateId);
            Require(options, r.WorkTownId, MetadataCategory.Town, "work town", r.WorkCityId);
        }
        else if (r.WorkStateId is not null || r.WorkCityId is not null || r.WorkTownId is not null)
        {
            throw new AppException("invalid_option", "State, city and town lists are only for work places in India. Type the city instead.");
        }

        var p = await LoadAsync(userId, ct);
        var now = time.GetUtcNow();

        // Caste may be changed, but every change is recorded.
        if (p.CasteId is not null && (p.CasteId != r.CasteId || p.SubCasteId != r.SubCasteId))
        {
            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.CreateVersion7(), ActorUserId = userId, Action = "profile.caste_change", CreatedAt = now,
                Details = $"caste {p.CasteId}/{p.SubCasteId} -> {r.CasteId}/{r.SubCasteId}",
            });
        }

        p.CasteId = r.CasteId;
        p.SubCasteId = r.SubCasteId;
        p.Gothram = Clean(r.Gothram);
        p.StarId = r.StarId;
        p.RasiId = r.RasiId;
        p.EducationId = r.EducationId;
        p.OccupationTypeId = r.OccupationTypeId;
        p.OccupationId = r.OccupationId;
        p.AnnualIncomeLakh = r.AnnualIncomeLakh;
        p.NativeStateId = r.NativeStateId;
        p.NativeCityId = r.NativeCityId;
        p.NativeTownId = r.NativeTownId;
        p.WorkCountryId = r.WorkCountryId;
        p.WorkStateId = worksInIndia ? r.WorkStateId : null;
        p.WorkCityId = worksInIndia ? r.WorkCityId : null;
        p.WorkTownId = worksInIndia ? r.WorkTownId : null;
        p.WorkCityText = worksInIndia ? null : Clean(r.WorkCityText);
        p.DietId = r.DietId;
        p.About = Clean(r.About);
        p.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return await ToResponseAsync(p, ct);
    }

    public async Task<MyProfileResponse> UpdatePhotoVisibilityAsync(Guid userId, UpdatePhotoVisibilityRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(request.Visibility)) throw new AppException("invalid_option", "Choose who can see your photos.");
        var p = await LoadAsync(userId, ct);
        p.PhotoVisibility = request.Visibility;
        p.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await ToResponseAsync(p, ct);
    }

    // ---------- helpers ----------

    private async Task<Dictionary<Guid, MetadataOption>> LoadOptionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
        => ids.Count == 0 ? [] : await db.MetadataOptions.AsNoTracking().Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, ct);

    private static void Require(Dictionary<Guid, MetadataOption> options, Guid? id, MetadataCategory category, string label, Guid? parentId = null)
    {
        if (id is null) return;
        if (!options.TryGetValue(id.Value, out var o) || o.Category != category || !o.IsActive)
            throw new AppException("invalid_option", $"Choose a valid {label}.");
        if (MetadataHierarchy.ParentOf(category) is not null && o.ParentId != parentId)
            throw new AppException("invalid_option", $"The {label} does not belong to the selection above it.");
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private async Task<MemberProfile> LoadAsync(Guid userId, CancellationToken ct)
        => await db.MemberProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct)
           ?? throw new AppException("not_found", "Profile not found.", 404);

    private async Task<MyProfileResponse> ToResponseAsync(MemberProfile p, CancellationToken ct)
    {
        Guid?[] refs =
        [
            p.MotherTongueId, p.CasteId, p.SubCasteId, p.StarId, p.RasiId, p.EducationId, p.OccupationTypeId, p.OccupationId,
            p.NativeStateId, p.NativeCityId, p.NativeTownId, p.WorkCountryId, p.WorkStateId, p.WorkCityId, p.WorkTownId, p.DietId,
        ];
        var ids = refs.Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();
        var names = await db.MetadataOptions.AsNoTracking().Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Name, ct);
        NamedRef? N(Guid? id) => id is not null && names.TryGetValue(id.Value, out var n) ? new NamedRef(id.Value, n) : null;

        var casteHasSubs = p.CasteId is not null && await db.MetadataOptions.AnyAsync(o => o.ParentId == p.CasteId && o.IsActive, ct);
        var missing = p.MissingTradition(casteHasSubs);
        var hasPhoto = await db.ProfilePhotos.AnyAsync(x => x.UserId == p.UserId, ct);
        var phoneVerified = await db.Users.AsNoTracking().AnyAsync(u => u.Id == p.UserId && u.PhoneNumberConfirmed, ct);

        bool[] filled =
        [
            p.BasicsCompleted, missing.Count == 0, p.EducationId is not null, p.OccupationId is not null,
            p.NativeCityId is not null, p.WorkCountryId is not null && (p.WorkCityId is not null || p.WorkCityText is not null),
            p.DietId is not null, !string.IsNullOrWhiteSpace(p.About), hasPhoto, phoneVerified,
        ];
        var percent = (int)Math.Round(100.0 * filled.Count(f => f) / filled.Length);

        return new MyProfileResponse(
            p.UserId, p.CreatedFor, p.FirstName, p.LastName, p.Gender, p.DateOfBirth, p.TimeOfBirth, p.MaritalStatus,
            N(p.MotherTongueId), p.HeightCm, N(p.CasteId), N(p.SubCasteId), p.Gothram, N(p.StarId), N(p.RasiId),
            N(p.EducationId), N(p.OccupationTypeId), N(p.OccupationId), p.AnnualIncomeLakh,
            N(p.NativeStateId), N(p.NativeCityId), N(p.NativeTownId),
            N(p.WorkCountryId), N(p.WorkStateId), N(p.WorkCityId), N(p.WorkTownId), p.WorkCityText,
            N(p.DietId), p.About, p.PhotoVisibility, p.BasicsCompleted, missing,
            VisibleToOthers: p.BasicsCompleted && missing.Count == 0,
            CompletionPercent: percent, PhoneVerified: phoneVerified);
    }
}
