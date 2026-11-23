using Microsoft.AspNetCore.Mvc;

namespace Matrimony.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Produces("application/json")]
public class PingController : ControllerBase
{
    /// <summary>Smoke-test endpoint used by the generated client and CI to prove the contract pipeline works.</summary>
    [HttpGet]
    public ActionResult<PingResponse> Get() => new PingResponse("ok", DateTimeOffset.UtcNow);
}

public sealed record PingResponse(string Status, DateTimeOffset ServerTime);
