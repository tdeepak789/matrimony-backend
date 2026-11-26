using Matrimony.Api.Infrastructure;
using Matrimony.Application.Discovery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Matrimony.Api.Controllers;

/// <summary>Search for matching profiles and view other members' profiles.</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
[Produces("application/json")]
public class DiscoverController(IDiscoveryService discovery) : ControllerBase
{
    /// <summary>Searches visible members of the opposite gender. Filters are hard filters; results are sorted by match %.</summary>
    [HttpPost("discover")]
    [Consumes("application/json")]
    public async Task<ActionResult<DiscoverResponse>> Search(DiscoverRequest request, CancellationToken ct)
        => await discovery.SearchAsync(User.GetUserId(), request, ct);

    /// <summary>Another member's profile, as the viewer may see it (photos follow the owner's privacy setting).</summary>
    [HttpGet("profiles/{userId:guid}")]
    public async Task<ActionResult<ProfileView>> Get(Guid userId, CancellationToken ct)
        => await discovery.GetProfileAsync(User.GetUserId(), userId, ct);

    [HttpGet("me/preferences")]
    public async Task<ActionResult<PartnerCriteria>> GetPreferences(CancellationToken ct)
        => await discovery.GetPreferencesAsync(User.GetUserId(), ct);

    [HttpPut("me/preferences")]
    [Consumes("application/json")]
    public async Task<ActionResult<PartnerCriteria>> SavePreferences(PartnerCriteria request, CancellationToken ct)
        => await discovery.SavePreferencesAsync(User.GetUserId(), request, ct);
}

[ApiController]
[Authorize]
[Route("api/v1/interests")]
[Produces("application/json")]
public class InterestsController(IInterestService interests) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<InterestItem>>> List([FromQuery] InterestBox box, CancellationToken ct)
        => Ok(await interests.ListAsync(User.GetUserId(), box, ct));

    [HttpGet("counts")]
    public async Task<ActionResult<InterestCounts>> Counts(CancellationToken ct)
        => await interests.CountsAsync(User.GetUserId(), ct);

    [HttpPost]
    [Consumes("application/json")]
    public async Task<ActionResult<InterestInfo>> Send(SendInterestRequest request, CancellationToken ct)
        => await interests.SendAsync(User.GetUserId(), request.ToUserId, ct);

    [HttpPost("{id:guid}/accept")]
    public async Task<ActionResult<InterestInfo>> Accept(Guid id, CancellationToken ct) => await interests.AcceptAsync(User.GetUserId(), id, ct);

    [HttpPost("{id:guid}/decline")]
    public async Task<ActionResult<InterestInfo>> Decline(Guid id, CancellationToken ct) => await interests.DeclineAsync(User.GetUserId(), id, ct);

    /// <summary>The sender takes back a pending interest.</summary>
    [HttpPost("{id:guid}/withdraw")]
    public async Task<ActionResult<InterestInfo>> Withdraw(Guid id, CancellationToken ct) => await interests.WithdrawAsync(User.GetUserId(), id, ct);

    /// <summary>Either member ends an accepted interest.</summary>
    [HttpPost("{id:guid}/revoke")]
    public async Task<ActionResult<InterestInfo>> Revoke(Guid id, CancellationToken ct) => await interests.RevokeAsync(User.GetUserId(), id, ct);
}

[ApiController]
[Authorize]
[Route("api/v1")]
[Produces("application/json")]
public class SocialController(ISocialService social) : ControllerBase
{
    [HttpGet("shortlist")]
    public async Task<ActionResult<IReadOnlyList<MemberCard>>> Shortlist(CancellationToken ct)
        => Ok(await social.ListShortlistAsync(User.GetUserId(), ct));

    [HttpPut("shortlist/{userId:guid}")]
    public async Task<IActionResult> AddToShortlist(Guid userId, CancellationToken ct)
    {
        await social.AddToShortlistAsync(User.GetUserId(), userId, ct);
        return NoContent();
    }

    [HttpDelete("shortlist/{userId:guid}")]
    public async Task<IActionResult> RemoveFromShortlist(Guid userId, CancellationToken ct)
    {
        await social.RemoveFromShortlistAsync(User.GetUserId(), userId, ct);
        return NoContent();
    }

    [HttpGet("blocks")]
    public async Task<ActionResult<IReadOnlyList<BlockedMember>>> Blocked(CancellationToken ct)
        => Ok(await social.ListBlockedAsync(User.GetUserId(), ct));

    /// <summary>Hides both members from each other everywhere.</summary>
    [HttpPut("blocks/{userId:guid}")]
    public async Task<IActionResult> Block(Guid userId, CancellationToken ct)
    {
        await social.BlockAsync(User.GetUserId(), userId, ct);
        return NoContent();
    }

    [HttpDelete("blocks/{userId:guid}")]
    public async Task<IActionResult> Unblock(Guid userId, CancellationToken ct)
    {
        await social.UnblockAsync(User.GetUserId(), userId, ct);
        return NoContent();
    }

    [HttpPost("reports")]
    [Consumes("application/json")]
    public async Task<IActionResult> Report(ReportRequest request, CancellationToken ct)
    {
        await social.ReportAsync(User.GetUserId(), request, ct);
        return NoContent();
    }
}
