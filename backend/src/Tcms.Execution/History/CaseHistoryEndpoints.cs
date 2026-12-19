using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Execution.History;

/// <summary>
/// A case's timeline — the Java <c>CaseHistoryController</c>. It sits under <c>/cases</c> and lives here because every row of the
/// answer is an execution. 404, never 403.
/// </summary>
public static class CaseHistoryEndpoints
{
    public static RouteGroupBuilder MapCaseHistoryEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId:guid}/cases/{caseId:guid}/history", HistoryAsync);
        return api;
    }

    /// <summary>Saying nothing is the current version: blending versions reports a pass rate over text that changed.</summary>
    internal static async Task<IResult> HistoryAsync(
        Guid projectId,
        Guid caseId,
        string? scope,
        int? caseVersionNo,
        HttpContext http,
        CaseHistoryService history,
        CancellationToken cancellationToken)
    {
        if (!QueryChoice.TryParse(scope, CaseHistoryScope.CURRENT_VERSION, out var requested))
        {
            return QueryChoice.Unknown<CaseHistoryScope>("Unknown history scope", "a history scope", scope);
        }

        return await history.HistoryAsync(http.User.UserId(), projectId, caseId, requested, caseVersionNo, cancellationToken) is { } found
            ? Results.Ok(found)
            : Results.NotFound();
    }
}
