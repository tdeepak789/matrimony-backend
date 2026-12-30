using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Identity;

/// <summary>
/// A mobile number belongs to the account that verified it by SMS. Unverified numbers are just details a member typed in,
/// so they never block anyone: only verified numbers are unique and only verified numbers can be used to sign in.
/// </summary>
public static class PhoneDirectory
{
    public static Task<AppUser?> VerifiedOwnerAsync(this AppDbContext db, string phone, CancellationToken ct)
        => db.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phone && u.PhoneNumberConfirmed, ct);
}
