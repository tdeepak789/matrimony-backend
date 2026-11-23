using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Matrimony.Api.Infrastructure;

public static class ClaimsExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(value, out var id) ? id : throw new UnauthorizedAccessException("Missing user id claim.");
    }
}
