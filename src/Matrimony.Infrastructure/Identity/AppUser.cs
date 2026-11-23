using Microsoft.AspNetCore.Identity;

namespace Matrimony.Infrastructure.Identity;

/// <summary>Login account. UserName is the normalised phone number; Email is required and unique.</summary>
public class AppUser : IdentityUser<Guid>
{
    /// <summary>False when the member deactivated their profile. Signing in again reactivates it.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
}

public static class Roles
{
    public const string Member = "Member";
    public const string Manager = "Manager";
    public const string Admin = "Admin";

    public static readonly string[] All = [Member, Manager, Admin];
}
