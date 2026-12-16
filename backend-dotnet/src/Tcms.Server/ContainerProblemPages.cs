using Microsoft.AspNetCore.Diagnostics;
using Tcms.Http;

namespace Tcms.Server;

/// <summary>
/// Gives a body to a refusal the framework made with none: no route matched (the unknown-path 404),
/// or a route matched but not its method (405) or media type (415).
/// </summary>
/// <remarks>
/// An endpoint's own empty status stays empty. A module answering 404 with no body does so on purpose —
/// "ungranted", "another company's" and "does not exist" must read the same, and a body explaining the
/// 404 is an oracle — so a request that reached a route endpoint is never given one here.
/// </remarks>
public static class ContainerProblemPages
{
    public static Task WriteAsync(StatusCodeContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var httpContext = context.HttpContext;
        return httpContext.GetEndpoint() is RouteEndpoint
            ? Task.CompletedTask
            : ContainerProblems.For(httpContext.Response.StatusCode).ExecuteAsync(httpContext);
    }
}
