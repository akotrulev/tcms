using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;

namespace Tcms.Assist;

/// <summary>
/// <c>requestDigest</c> (plan 049). Like the other requests for AI work it answers <c>409 assist-disabled</c> with AI off
/// rather than disappearing.
/// </summary>
internal static class DigestRequestEndpoints
{
    public static void MapDigestRequestEndpoint(this RouteGroupBuilder api) =>
        api.MapPost("/projects/{projectId:guid}/digest/request", RequestAsync);

    internal static async Task<IResult> RequestAsync(
        Guid projectId,
        DigestRequestBody body,
        HttpContext http,
        DigestProjects projects,
        DigestRequests requests,
        AiJobReader reader,
        CancellationToken cancellationToken)
    {
        var projectKey = await projects.KeyOfAsync(projectId, cancellationToken);
        return await requests.AskAsync(http.User.UserId(), projectId, projectKey, body.Since, cancellationToken) switch
        {
            DigestRequestOutcome.Queued queued =>
                await reader.FindAsync(projectId, queued.JobId, cancellationToken) is { } job
                    ? Results.Accepted((string?)null, job)
                    : Results.NotFound(),
            DigestRequestOutcome.Unreachable => Results.NotFound(),
            DigestRequestOutcome.PersonRequired => ProblemResults.PersonRequired(),
            DigestRequestOutcome.Denied =>
                ProblemResults.Forbidden("You do not have permission to contribute to this project."),
            DigestRequestOutcome.BadPeriod => ProblemResults.BadRequest(
                new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["since"] = ["The period must be 1d, 7d or 30d."],
                }),
            DigestRequestOutcome.AssistDisabled => ProblemResults.AssistDisabled(),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        };
    }
}
