using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// The company's and a project's audit trail — the Java <c>AuditLogController</c>: 404 for an unreachable project, 403
/// with the key for a missing permission (never an empty page), else the page.
/// </summary>
public static class AuditLogEndpoints
{
    public static RouteGroupBuilder MapAuditLogEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId:guid}/audit-events", ForProjectAsync);
        api.MapGet("/audit-events", ForCompanyAsync);
        return api;
    }

    internal static async Task<IResult> ForProjectAsync(
        Guid projectId,
        Guid? actorUserId,
        string? action,
        DateTimeOffset? occurredAfter,
        DateTimeOffset? occurredBefore,
        int? page,
        int? size,
        HttpContext http,
        AuditLogService trail,
        CancellationToken cancellationToken) =>
        Respond(
            await trail.ForProjectAsync(
                http.User.UserId(),
                projectId,
                new AuditLogQuery(null, actorUserId, action, occurredAfter, occurredBefore, page, size),
                cancellationToken),
            "You do not have permission to see this project's audit trail.",
            AuditLogService.ReadProjectAudit,
            ProblemScope.PROJECT);

    internal static async Task<IResult> ForCompanyAsync(
        Guid? projectId,
        Guid? actorUserId,
        string? action,
        DateTimeOffset? occurredAfter,
        DateTimeOffset? occurredBefore,
        int? page,
        int? size,
        HttpContext http,
        AuditLogService trail,
        CancellationToken cancellationToken) =>
        Respond(
            await trail.ForCompanyAsync(
                http.User.UserId(),
                new AuditLogQuery(projectId, actorUserId, action, occurredAfter, occurredBefore, page, size),
                cancellationToken),
            "You do not have permission to see this company's audit trail.",
            AuditLogService.ReadCompanyAudit,
            ProblemScope.COMPANY);

    private static IResult Respond(AuditTrail gated, string refusal, string permission, ProblemScope scope) => gated switch
    {
        AuditTrail.Allowed allowed => Results.Ok(allowed.Page),
        AuditTrail.Denied => ProblemResults.Forbidden(refusal, permission, scope),
        AuditTrail.Unreachable => Results.NotFound(),
        _ => throw new InvalidOperationException($"Unmapped audit trail outcome {gated.GetType().Name}."),
    };
}
