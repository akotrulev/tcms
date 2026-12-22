using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Time;

/// <summary><c>/time/rollup</c> — the Java <c>RollupController</c>.</summary>
public static class RollupEndpoints
{
    /// <summary>The contract's cap, which bounds the <c>IN</c> list.</summary>
    private const int MaxKeys = 200;

    private const string NotRead = "You do not have permission to read this issue.";

    public static RouteGroupBuilder MapRollupEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Time);
        module.MapGet("/time/rollup/issues/{key}", ForIssueAsync);
        module.MapGet("/time/rollup/issues", ForIssuesAsync);
        module.MapGet("/time/rollup/epics/{key}", ForEpicAsync);
        return api;
    }

    internal static async Task<IResult> ForIssueAsync(
        string key, HttpContext http, RollupService rollups, CancellationToken cancellationToken) =>
        TimeResults.Answer(await rollups.ForIssueAsync(http.User.UserId(), key, cancellationToken), NotRead);

    /// <summary>Answers a shorter list rather than gating: see <see cref="RollupService.ForIssuesAsync"/>.</summary>
    internal static async Task<IResult> ForIssuesAsync(
        HttpContext http, RollupService rollups, CancellationToken cancellationToken)
    {
        var values = http.Request.Query["key"];
        if (values.Count == 0)
        {
            return ContainerProblems.For(StatusCodes.Status400BadRequest);
        }

        var keys = TimeQuery.List(values);
        return keys.Count is 0 or > MaxKeys
            ? ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["key"] = [$"Ask for between 1 and {MaxKeys} issue keys."],
            })
            : Results.Json(await rollups.ForIssuesAsync(http.User.UserId(), keys, cancellationToken));
    }

    internal static async Task<IResult> ForEpicAsync(
        string key, HttpContext http, RollupService rollups, CancellationToken cancellationToken) =>
        TimeResults.Answer(await rollups.ForEpicAsync(http.User.UserId(), key, cancellationToken), NotRead);
}
