using Matrimony.Api.Infrastructure;
using Matrimony.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Matrimony.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
[Consumes("application/json")]
[EnableRateLimiting("auth")]
public class AuthController(IAuthService auth, IWebHostEnvironment env) : ControllerBase
{
    private const string RefreshCookie = "refresh_token";

    /// <summary>Starts sign-up: creates an unverified account and sends a code to the phone and the email.</summary>
    [HttpPost("register")]
    [EnableRateLimiting("otp")]
    public async Task<ActionResult<RegisterResponse>> Register(RegisterRequest request, CancellationToken ct)
        => await auth.RegisterAsync(request, ct);

    /// <summary>Confirms both codes, activates the account and signs the member in.</summary>
    [HttpPost("register/verify")]
    public async Task<ActionResult<AuthResponse>> VerifyRegistration(VerifyRegistrationRequest request, CancellationToken ct)
        => Issue(await auth.VerifyRegistrationAsync(request, ct));

    [HttpPost("register/resend")]
    [EnableRateLimiting("otp")]
    public async Task<IActionResult> ResendOtp(ResendOtpRequest request, CancellationToken ct)
    {
        await auth.ResendOtpAsync(request, ct);
        return Accepted();
    }

    /// <summary>Signs in with mobile number or email plus password. Reactivates a deactivated profile.</summary>
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
        => Issue(await auth.LoginAsync(request, ct));

    /// <summary>Exchanges the httpOnly refresh cookie for a new access token (and a rotated cookie).</summary>
    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
        => Issue(await auth.RefreshAsync(Request.Cookies[RefreshCookie], ct));

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(Request.Cookies[RefreshCookie], ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTimeOffset.UtcNow));
        return NoContent();
    }

    /// <summary>Sends a reset code. Always answers 202 so accounts cannot be discovered.</summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting("otp")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await auth.ForgotPasswordAsync(request, ct);
        return Accepted();
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(User.GetUserId(), request, ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTimeOffset.UtcNow));
        return NoContent();
    }

    private AuthResponse Issue(AuthSession session)
    {
        Response.Cookies.Append(RefreshCookie, session.RefreshToken, CookieOptions(session.RefreshTokenExpiresAt));
        return session.Response;
    }

    private CookieOptions CookieOptions(DateTimeOffset expires) => new()
    {
        HttpOnly = true,
        Secure = !env.IsDevelopment(),
        SameSite = SameSiteMode.Lax,
        Path = "/api/v1/auth",
        Expires = expires,
    };
}
