using Matrimony.Api.Infrastructure;
using Matrimony.Application.Support;
using Matrimony.Domain.Staff;
using Matrimony.Domain.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Matrimony.Api.Controllers;

/// <summary>The signed-in member's support requests.</summary>
[ApiController]
[Authorize]
[Route("api/v1/me/tickets")]
[Produces("application/json")]
public class MyTicketsController(ISupportService support) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TicketListItem>>> List(CancellationToken ct) => Ok(await support.ListMineAsync(User.GetUserId(), ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TicketDetail>> Get(Guid id, CancellationToken ct) => await support.GetMineAsync(User.GetUserId(), id, ct);

    [HttpPost]
    [Consumes("application/json")]
    public async Task<ActionResult<TicketDetail>> Create(CreateTicketRequest request, CancellationToken ct) => await support.CreateAsync(User.GetUserId(), request, ct);

    [HttpPost("{id:guid}/messages")]
    [Consumes("application/json")]
    public async Task<ActionResult<TicketDetail>> Reply(Guid id, TicketMessageRequest request, CancellationToken ct)
        => await support.ReplyAsync(User.GetUserId(), id, request, ct);

    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<TicketDetail>> Close(Guid id, CancellationToken ct) => await support.CloseAsync(User.GetUserId(), id, ct);

    /// <summary>After staff approved a mobile number change: sends a code to the new number.</summary>
    [HttpPost("{id:guid}/phone/send-code")]
    [EnableRateLimiting("otp")]
    public async Task<IActionResult> SendPhoneCode(Guid id, CancellationToken ct)
    {
        await support.SendPhoneCodeAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/phone/verify")]
    [Consumes("application/json")]
    [EnableRateLimiting("otp")]
    public async Task<ActionResult<TicketDetail>> VerifyPhone(Guid id, VerifyPhoneRequest request, CancellationToken ct)
        => await support.VerifyPhoneAsync(User.GetUserId(), id, request, ct);
}

/// <summary>The staff ticket queue. Needs the "handle support tickets" permission for Managers.</summary>
[ApiController]
[Authorize(Roles = "Admin,Manager")]
[RequirePermission(StaffPermissions.HandleTickets)]
[Route("api/v1/admin/tickets")]
[Produces("application/json")]
public class AdminTicketsController(ISupportService support) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TicketListItem>>> Queue(
        [FromQuery] TicketStatus? status, [FromQuery] TicketCategory? category, [FromQuery] bool mine = false, CancellationToken ct = default)
        => Ok(await support.QueueAsync(status, category, mine, User.GetUserId(), ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TicketDetail>> Get(Guid id, CancellationToken ct) => await support.GetForStaffAsync(id, ct);

    [HttpPost("{id:guid}/messages")]
    [Consumes("application/json")]
    public async Task<ActionResult<TicketDetail>> Reply(Guid id, TicketMessageRequest request, CancellationToken ct)
        => await support.StaffReplyAsync(User.GetUserId(), id, request, ct);

    [HttpPost("{id:guid}/status")]
    [Consumes("application/json")]
    public async Task<ActionResult<TicketDetail>> SetStatus(Guid id, TicketStatusRequest request, CancellationToken ct)
        => await support.SetStatusAsync(User.GetUserId(), id, request.Status, ct);

    /// <summary>Assigns to the given staff member, or unassigns when userId is empty.</summary>
    [HttpPost("{id:guid}/assign")]
    [Consumes("application/json")]
    public async Task<ActionResult<TicketDetail>> Assign(Guid id, AssignTicketRequest request, CancellationToken ct)
        => await support.AssignAsync(User.GetUserId(), id, request.UserId, ct);

    /// <summary>Approves a mobile number change; the member then verifies a code sent to the new number.</summary>
    [HttpPost("{id:guid}/approve-phone")]
    public async Task<ActionResult<TicketDetail>> ApprovePhone(Guid id, CancellationToken ct) => await support.ApprovePhoneChangeAsync(User.GetUserId(), id, ct);

    /// <summary>Applies the requested date of birth to the member's profile and resolves the ticket (audit-logged).</summary>
    [HttpPost("{id:guid}/apply-dob")]
    public async Task<ActionResult<TicketDetail>> ApplyDob(Guid id, CancellationToken ct) => await support.ApplyDobChangeAsync(User.GetUserId(), id, ct);
}
