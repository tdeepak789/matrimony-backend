using Matrimony.Api.Infrastructure;
using Matrimony.Application.Auth;
using Matrimony.Application.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Matrimony.Api.Controllers;

/// <summary>The signed-in member's own account and profile.</summary>
[ApiController]
[Authorize]
[Route("api/v1/me")]
[Produces("application/json")]
[Consumes("application/json")]
public class MeController(IAuthService auth, IProfileService profiles) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CurrentUser>> Get(CancellationToken ct)
        => await auth.GetCurrentUserAsync(User.GetUserId(), ct);

    /// <summary>The member's mobile number and whether it is verified. Verification is optional and only counts towards profile completion.</summary>
    [HttpGet("phone")]
    public async Task<ActionResult<PhoneStatus>> GetPhone(CancellationToken ct)
        => await auth.GetPhoneAsync(User.GetUserId(), ct);

    /// <summary>Corrects a mobile number that is not verified yet.</summary>
    [HttpPut("phone")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<PhoneStatus>> UpdatePhone(UpdatePhoneRequest request, CancellationToken ct)
        => await auth.UpdatePhoneAsync(User.GetUserId(), request, ct);

    [HttpPost("phone/send-code")]
    [EnableRateLimiting("otp")]
    public async Task<IActionResult> SendPhoneCode(CancellationToken ct)
    {
        await auth.SendPhoneCodeAsync(User.GetUserId(), ct);
        return NoContent();
    }

    [HttpPost("phone/verify")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<PhoneStatus>> VerifyPhone(ConfirmPhoneRequest request, CancellationToken ct)
        => await auth.ConfirmPhoneAsync(User.GetUserId(), request, ct);

    [HttpGet("profile")]
    public async Task<ActionResult<MyProfileResponse>> GetProfile(CancellationToken ct)
        => await profiles.GetAsync(User.GetUserId(), ct);

    [HttpPut("profile/basics")]
    public async Task<ActionResult<MyProfileResponse>> UpdateBasics(UpdateBasicsRequest request, CancellationToken ct)
        => await profiles.UpdateBasicsAsync(User.GetUserId(), request, ct);

    /// <summary>Tradition, career, places and about. Partial saves are fine; the profile is hidden until tradition is complete.</summary>
    [HttpPut("profile/details")]
    public async Task<ActionResult<MyProfileResponse>> UpdateDetails(UpdateDetailsRequest request, CancellationToken ct)
        => await profiles.UpdateDetailsAsync(User.GetUserId(), request, ct);

    [HttpPut("profile/photo-visibility")]
    public async Task<ActionResult<MyProfileResponse>> UpdatePhotoVisibility(UpdatePhotoVisibilityRequest request, CancellationToken ct)
        => await profiles.UpdatePhotoVisibilityAsync(User.GetUserId(), request, ct);

    /// <summary>Hides the profile and signs the member out everywhere. Signing in again reactivates it.</summary>
    [HttpPost("deactivate")]
    public async Task<IActionResult> Deactivate(CancellationToken ct)
    {
        await auth.DeactivateAsync(User.GetUserId(), ct);
        return NoContent();
    }
}
