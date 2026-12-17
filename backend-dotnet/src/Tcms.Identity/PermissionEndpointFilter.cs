using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.Identity;

/// <summary>
/// Refuses a request whose caller does not hold one permission, asked of the request scope's
/// <see cref="IPermissionEvaluator"/> — so it is capped by the request's API token and memoized with the handler's own
/// questions. The question follows the request: on the route's <c>{projectId}</c> when there is one, company-wide when a
/// company is open, instance-wide otherwise.
/// </summary>
/// <remarks>
/// A project the caller cannot read answers a bodiless <c>404</c>, exactly as a project that does not exist (§6t: never a
/// 403 that confirms it is there); a readable one without the permission answers the 403 naming it.
/// </remarks>
internal sealed class PermissionEndpointFilter(string permission) : IEndpointFilter
{
    public const string ProjectRouteValue = "projectId";

    private const string ProjectRead = "project:read";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        var userId = http.User.UserId();
        var evaluator = http.RequestServices.GetRequiredService<IPermissionEvaluator>();
        var companyId = http.RequestServices.GetRequiredService<ICompanyContext>().CompanyId;
        var cancellation = http.RequestAborted;
        if (companyId is null)
        {
            return (await evaluator.EvaluateInstanceWideAsync(userId, cancellation)).Has(permission)
                ? await next(context)
                : Refused(ProblemScope.SYSTEM, "on this instance");
        }

        if (http.Request.RouteValues.TryGetValue(ProjectRouteValue, out var routeValue)
            && Guid.TryParse(routeValue?.ToString(), out var projectId))
        {
            var onProject = await evaluator.EvaluateAsync(userId, projectId, cancellation);
            if (!onProject.Has(ProjectRead))
            {
                return Results.NotFound();
            }

            return onProject.Has(permission) ? await next(context) : Refused(ProblemScope.PROJECT, "on this project");
        }

        return (await evaluator.EvaluateCompanyWideAsync(userId, cancellation)).Has(permission)
            ? await next(context)
            : Refused(ProblemScope.COMPANY, "in this company");
    }

    private ProblemResult Refused(ProblemScope scope, string where) =>
        ProblemResults.Forbidden($"This needs the {permission} permission {where}, which you do not hold.", permission, scope);
}
