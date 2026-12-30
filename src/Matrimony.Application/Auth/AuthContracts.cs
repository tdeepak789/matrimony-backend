using System.ComponentModel.DataAnnotations;
using Matrimony.Domain.Members;

namespace Matrimony.Application.Auth;

public sealed record RegisterRequest(
    [Required, StringLength(20, MinimumLength = 8)] string Phone,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    ProfileCreatedFor CreatedFor);

public sealed record RegisterResponse(Guid RegistrationId, string PhoneMasked, string EmailMasked, bool PhoneVerificationRequired);

public sealed record VerifyRegistrationRequest(
    Guid RegistrationId,
    [StringLength(6, MinimumLength = 6)] string? PhoneCode,
    [Required, StringLength(6, MinimumLength = 6)] string EmailCode);

public enum ResendChannel { Phone = 1, Email = 2 }

public sealed record ResendOtpRequest(Guid RegistrationId, ResendChannel Channel);

public sealed record LoginRequest(
    [Required, StringLength(254)] string Identifier,
    [Required, StringLength(128)] string Password);

public sealed record ForgotPasswordRequest([Required, StringLength(254)] string Identifier);

public sealed record ResetPasswordRequest(
    [Required, StringLength(254)] string Identifier,
    [Required, StringLength(6, MinimumLength = 6)] string Code,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword);

public sealed record ChangePasswordRequest(
    [Required, StringLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword);

public sealed record CurrentUser(Guid Id, string Email, string Phone, bool PhoneVerified, string[] Roles, bool ProfileBasicsCompleted);

/// <summary>The member's mobile number and whether it has been verified by SMS.</summary>
public sealed record PhoneStatus(string Phone, bool Verified);

public sealed record UpdatePhoneRequest([Required, StringLength(20, MinimumLength = 8)] string Phone);

public sealed record ConfirmPhoneRequest([Required, StringLength(6, MinimumLength = 6)] string Code);

public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, CurrentUser User, bool Reactivated = false);

/// <summary>What the service hands the HTTP layer: the JSON body plus the refresh token for the httpOnly cookie.</summary>
public sealed record AuthSession(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
