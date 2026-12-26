using System.Security.Claims;
using Matrimony.Application.Staff;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Matrimony.Api.Infrastructure;

/// <summary>
/// Staff endpoints that a Manager may use only when the Site Admin switched the permission on
/// (Admins always pass). Combine with <c>[Authorize(Roles = "Admin,Manager")]</c>; the API checks this on every call,
/// so hiding a button in the web app is only a convenience.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequirePermissionAttribute(string permission) : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        var permissions = context.HttpContext.RequestServices.GetRequiredService<IPermissionService>();
        if (await permissions.HasAsync(roles, permission, context.HttpContext.RequestAborted)) return;

        var problem = new ProblemDetails { Status = StatusCodes.Status403Forbidden, Title = "You do not have permission to do this." };
        problem.Extensions["code"] = "permission_denied";
        context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status403Forbidden };
    }
}
