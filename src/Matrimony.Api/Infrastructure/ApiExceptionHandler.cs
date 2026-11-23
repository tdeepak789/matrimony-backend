using Matrimony.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Matrimony.Api.Infrastructure;

/// <summary>Turns expected failures (<see cref="AppException"/>) into RFC 9457 problem responses with a stable "code".</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not AppException app) return false;

        http.Response.StatusCode = app.Status;
        var problem = new ProblemDetails { Status = app.Status, Title = app.Message };
        problem.Extensions["code"] = app.Code;
        if (app.Extensions is not null)
            foreach (var (key, value) in app.Extensions) problem.Extensions[key] = value;

        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem, Exception = exception });
    }
}
