namespace Matrimony.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "matrimony-api";
    public string Audience { get; set; } = "matrimony-web";

    /// <summary>HMAC signing key, at least 32 characters. Supply through secrets or Key Vault in production.</summary>
    public string SigningKey { get; set; } = "";

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}

public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    /// <summary>Key used to hash codes (HMAC-SHA256). Supply through secrets or Key Vault in production.</summary>
    public string HmacKey { get; set; } = "";

    public int ExpiryMinutes { get; set; } = 10;
    public int MaxFailedAttempts { get; set; } = 5;
    public int ResendCooldownSeconds { get; set; } = 60;
    public int MaxPerTargetPerDay { get; set; } = 5;

    /// <summary>
    /// When true, sign-up also needs an SMS code for the mobile number (the original behaviour). When false (default) sign-up
    /// verifies the email only and the mobile number can be verified later from the member's profile.
    /// </summary>
    public bool RequirePhoneVerification { get; set; }

    /// <summary>Development only: write codes to the log so they can be used without a real SMS gateway.</summary>
    public bool LogCodes { get; set; }
}
