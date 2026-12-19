using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Execution.History;

/// <summary>A suite's history — the Java <c>SuiteHistoryController</c>. No query parameters; 404, never 403.</summary>
public static class SuiteHistoryEndpoints
{
    public static RouteGroupBuilder MapSuiteHistoryEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId:guid}/suites/{suiteId:guid}/history", HistoryAsync);
        return api;
    }

    internal static async Task<IResult> HistoryAsync(
        Guid projectId, Guid suiteId, HttpContext http, ISuiteHistory history, CancellationToken cancellationToken) =>
        await history.HistoryAsync(http.User.UserId(), projectId, suiteId, cancellationToken) is { } found
            ? Results.Ok(found)
            : Results.NotFound();
}
