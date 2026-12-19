using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>Search, preview and filing — the Java <c>TrackerIssueController</c>.</summary>
public static class TrackerIssueEndpoints
{
    private const string Issues = "/projects/{projectId:guid}/tracker/issues";

    public static RouteGroupBuilder MapTrackerIssueEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Issues, SearchAsync);
        api.MapGet(Issues + "/{issueId}", LookupAsync);
        api.MapPost(Issues, FileAsync);
        return api;
    }

    internal static async Task<IResult> SearchAsync(
        Guid projectId,
        string q,
        Guid? bindingId,
        HttpContext http,
        TrackerIssueService issues,
        CancellationToken cancellationToken) =>
        await issues.SearchAsync(http.User.UserId(), projectId, q, bindingId, cancellationToken) is { } found
            ? Results.Ok(found)
            : Results.NotFound();

    internal static async Task<IResult> LookupAsync(
        Guid projectId,
        string issueId,
        Guid? bindingId,
        HttpContext http,
        TrackerIssueService issues,
        CancellationToken cancellationToken) =>
        await issues.LookupAsync(http.User.UserId(), projectId, issueId, bindingId, cancellationToken) is { } found
            ? Results.Ok(found)
            : Results.NotFound();

    /// <summary>201 when the issue is filed, 200 with the one already filed when the <c>Idempotency-Key</c> is replayed.</summary>
    internal static async Task<IResult> FileAsync(
        Guid projectId, TrackerIssueBody body, HttpContext http, TrackerIssueService issues, CancellationToken cancellationToken)
    {
        var key = http.Request.Headers["Idempotency-Key"].ToString().Trim();
        var outcome = await issues.FileAsync(
            http.User.UserId(), projectId, body, key.Length == 0 ? null : key, cancellationToken);
        return outcome switch
        {
            TrackerIssueWrite.Filed { Created: true } filed => Results.Created((string?)null, filed.View),
            TrackerIssueWrite.Filed filed => Results.Ok(filed.View),
            TrackerIssueWrite.NotFound => Results.NotFound(),
            TrackerIssueWrite.Forbidden => ProblemResults.Forbidden(
                "You do not have permission to file defects in this project.",
                TrackerIssueService.CreateDefect,
                ProblemScope.PROJECT),
            TrackerIssueWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            TrackerIssueWrite.NotConnected => ProblemResults.TrackerNotConnected(),
            TrackerIssueWrite.Unavailable unavailable => ProblemResults.TrackerUnavailable(unavailable.Detail),
            _ => throw new InvalidOperationException($"An unmapped filing outcome: {outcome.GetType().Name}."),
        };
    }
}
