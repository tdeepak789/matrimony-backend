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
    [Required, StringLength(40)] string MotherTongue,
    [Range(120, 230)] int HeightCm);

public sealed record MyProfileResponse(
    Guid UserId,
    ProfileCreatedFor CreatedFor,
    string? FirstName,
    string? LastName,
    Gender? Gender,
    DateOnly? DateOfBirth,
    TimeOnly? TimeOfBirth,
    MaritalStatus? MaritalStatus,
    string? MotherTongue,
    int? HeightCm,
    bool BasicsCompleted);

public interface IProfileService
{
    Task<MyProfileResponse> GetAsync(Guid userId, CancellationToken ct);
    Task<MyProfileResponse> UpdateBasicsAsync(Guid userId, UpdateBasicsRequest request, CancellationToken ct);
}
