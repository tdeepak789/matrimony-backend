using Matrimony.Application.Common;
using Matrimony.Application.Profiles;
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
        await EnsureOptionAsync(request.MotherTongueId, MetadataCategory.MotherTongue, "mother tongue", ct);

        var p = await LoadAsync(userId, ct);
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

    /// <summary>Rejects ids that are unknown, hidden, or from the wrong list.</summary>
    private async Task EnsureOptionAsync(Guid id, MetadataCategory category, string label, CancellationToken ct)
    {
        if (!await db.MetadataOptions.AnyAsync(o => o.Id == id && o.Category == category && o.IsActive, ct))
            throw new AppException("invalid_option", $"Choose a valid {label}.");
    }

    private async Task<MemberProfile> LoadAsync(Guid userId, CancellationToken ct)
        => await db.MemberProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct)
           ?? throw new AppException("not_found", "Profile not found.", 404);

    private async Task<MyProfileResponse> ToResponseAsync(MemberProfile p, CancellationToken ct)
    {
        var tongue = p.MotherTongueId is null
            ? null
            : await db.MetadataOptions.Where(o => o.Id == p.MotherTongueId).Select(o => o.Name).FirstOrDefaultAsync(ct);
        return new MyProfileResponse(
            p.UserId, p.CreatedFor, p.FirstName, p.LastName, p.Gender, p.DateOfBirth, p.TimeOfBirth,
            p.MaritalStatus, p.MotherTongueId, tongue, p.HeightCm, p.BasicsCompleted);
    }
}
