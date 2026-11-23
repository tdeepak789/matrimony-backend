using Matrimony.Application.Common;
using Matrimony.Application.Profiles;
using Matrimony.Domain.Members;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Profiles;

public sealed class ProfileService(AppDbContext db, TimeProvider time) : IProfileService
{
    public async Task<MyProfileResponse> GetAsync(Guid userId, CancellationToken ct)
        => ToResponse(await LoadAsync(userId, ct));

    public async Task<MyProfileResponse> UpdateBasicsAsync(Guid userId, UpdateBasicsRequest request, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        if (request.DateOfBirth > today.AddYears(-18))
            throw new AppException("underage", "Members must be at least 18 years old.");
        if (request.DateOfBirth < today.AddYears(-100))
            throw new AppException("invalid_dob", "Enter a valid date of birth.");

        var p = await LoadAsync(userId, ct);
        p.FirstName = request.FirstName.Trim();
        p.LastName = request.LastName.Trim();
        p.Gender = request.Gender;
        p.DateOfBirth = request.DateOfBirth;
        p.TimeOfBirth = request.TimeOfBirth;
        p.MaritalStatus = request.MaritalStatus;
        p.MotherTongue = request.MotherTongue.Trim();
        p.HeightCm = request.HeightCm;
        p.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return ToResponse(p);
    }

    private async Task<MemberProfile> LoadAsync(Guid userId, CancellationToken ct)
        => await db.MemberProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct)
           ?? throw new AppException("not_found", "Profile not found.", 404);

    private static MyProfileResponse ToResponse(MemberProfile p) => new(
        p.UserId, p.CreatedFor, p.FirstName, p.LastName, p.Gender, p.DateOfBirth, p.TimeOfBirth,
        p.MaritalStatus, p.MotherTongue, p.HeightCm, p.BasicsCompleted);
}
