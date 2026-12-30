using Microsoft.AspNetCore.Identity;

namespace Matrimony.Infrastructure.Identity;

/// <summary>Login account. UserName is the lower-case email (the sign-in name); the mobile number is PhoneNumber and only counts as a sign-in once PhoneNumberConfirmed.</summary>
public class AppUser : IdentityUser<Guid>
{
    /// <summary>False when the member deactivated their profile. Signing in again reactivates it.</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Set when staff suspended the account. Unlike a member's own deactivation, signing in does not undo it.</summary>
    public DateTimeOffset? SuspendedAt { get; set; }
}

public static class Roles
{
    public const string Member = "Member";
    public const string Manager = "Manager";
    public const string Admin = "Admin";

    public static readonly string[] All = [Member, Manager, Admin];
}

/// <summary>One-time creation of the first Site Admin. Supply through secrets; remove once the admin exists.</summary>
public sealed class BootstrapOptions
{
    public const string SectionName = "Bootstrap";
    public string? AdminEmail { get; set; }
    public string? AdminPhone { get; set; }
    public string? AdminPassword { get; set; }
}
