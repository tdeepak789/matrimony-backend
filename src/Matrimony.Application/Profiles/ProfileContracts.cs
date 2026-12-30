using System.ComponentModel.DataAnnotations;
using Matrimony.Domain.Members;

namespace Matrimony.Application.Profiles;

public sealed record UpdateBasicsRequest(
    [Required, StringLength(60)] string FirstName,
    [Required, StringLength(60)] string LastName,
    Gender Gender,
    DateOnly DateOfBirth,
    TimeOnly? TimeOfBirth,
    MaritalStatus MaritalStatus,
    Guid MotherTongueId,
    [Range(120, 230)] int HeightCm);

/// <summary>
/// Tradition, career, places and about. Every field is optional so members can save as they go;
/// the profile stays hidden from others until the tradition details are complete.
/// </summary>
public sealed record UpdateDetailsRequest(
    Guid? CasteId,
    Guid? SubCasteId,
    [StringLength(60)] string? Gothram,
    Guid? StarId,
    Guid? RasiId,
    Guid? EducationId,
    Guid? OccupationTypeId,
    Guid? OccupationId,
    [Range(0, 10000)] int? AnnualIncomeLakh,
    Guid? NativeStateId,
    Guid? NativeCityId,
    Guid? NativeTownId,
    Guid? WorkCountryId,
    Guid? WorkStateId,
    Guid? WorkCityId,
    Guid? WorkTownId,
    [StringLength(80)] string? WorkCityText,
    Guid? DietId,
    [StringLength(1000)] string? About);

public sealed record UpdatePhotoVisibilityRequest(PhotoVisibility Visibility);

public sealed record NamedRef(Guid Id, string Name);

public sealed record MyProfileResponse(
    Guid UserId,
    ProfileCreatedFor CreatedFor,
    string? FirstName,
    string? LastName,
    Gender? Gender,
    DateOnly? DateOfBirth,
    TimeOnly? TimeOfBirth,
    MaritalStatus? MaritalStatus,
    NamedRef? MotherTongue,
    int? HeightCm,
    NamedRef? Caste,
    NamedRef? SubCaste,
    string? Gothram,
    NamedRef? Star,
    NamedRef? Rasi,
    NamedRef? Education,
    NamedRef? OccupationType,
    NamedRef? Occupation,
    int? AnnualIncomeLakh,
    NamedRef? NativeState,
    NamedRef? NativeCity,
    NamedRef? NativeTown,
    NamedRef? WorkCountry,
    NamedRef? WorkState,
    NamedRef? WorkCity,
    NamedRef? WorkTown,
    string? WorkCityText,
    NamedRef? Diet,
    string? About,
    PhotoVisibility PhotoVisibility,
    bool BasicsCompleted,
    IReadOnlyList<string> MissingTradition,
    bool VisibleToOthers,
    int CompletionPercent,
    bool PhoneVerified);

public interface IProfileService
{
    Task<MyProfileResponse> GetAsync(Guid userId, CancellationToken ct);
    Task<MyProfileResponse> UpdateBasicsAsync(Guid userId, UpdateBasicsRequest request, CancellationToken ct);
    Task<MyProfileResponse> UpdateDetailsAsync(Guid userId, UpdateDetailsRequest request, CancellationToken ct);
    Task<MyProfileResponse> UpdatePhotoVisibilityAsync(Guid userId, UpdatePhotoVisibilityRequest request, CancellationToken ct);
}

// ---------- photos ----------

public enum PhotoSize { Thumb = 1, Large = 2 }

public sealed record PhotoResponse(Guid Id, int SortOrder, bool IsPrimary, string ThumbUrl, string LargeUrl, int Width, int Height);

public sealed record ReorderPhotosRequest([Required, MinLength(1), MaxLength(6)] IReadOnlyList<Guid> PhotoIds);

public sealed record PhotoContent(Stream Content, string ContentType);

public interface IPhotoService
{
    Task<IReadOnlyList<PhotoResponse>> ListMineAsync(Guid userId, CancellationToken ct);
    Task<PhotoResponse> UploadAsync(Guid userId, Stream content, long length, CancellationToken ct);
    Task<IReadOnlyList<PhotoResponse>> ReorderAsync(Guid userId, ReorderPhotosRequest request, CancellationToken ct);
    Task DeleteAsync(Guid userId, Guid photoId, CancellationToken ct);

    /// <summary>Opens a photo for a signed, short-lived URL. Returns null when the link is invalid or expired.</summary>
    Task<PhotoContent?> OpenSignedAsync(Guid photoId, PhotoSize size, long expires, string signature, CancellationToken ct);
}
