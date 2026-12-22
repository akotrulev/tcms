using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Issues;

/// <summary><c>/issues/{key}/needs/{needsKey}</c>: <c>key</c> needs <c>needsKey</c> (plan 042).</summary>
public static class IssueNeedEndpoints
{
    private const string Need = "/issues/{key}/needs/{needsKey}";

    public static RouteGroupBuilder MapIssueNeedEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPut(Need, AddAsync);
        api.MapDelete(Need, RemoveAsync);
        return api;
    }

    internal static async Task<IResult> AddAsync(
        string key, string needsKey, HttpContext http, IssueNeedService needs, CancellationToken cancellationToken) =>
        Answer(await needs.AddAsync(http.User.UserId(), key, needsKey, cancellationToken));

    internal static async Task<IResult> RemoveAsync(
        string key, string needsKey, HttpContext http, IssueNeedService needs, CancellationToken cancellationToken) =>
        Answer(await needs.RemoveAsync(http.User.UserId(), key, needsKey, cancellationToken));

    internal static IResult Answer(IssueWrite outcome) => outcome switch
    {
        IssueWrite.Updated updated => Results.Ok(updated.View),
        IssueWrite.Refused refused => ProblemResults.NeedRefused(refused.Type, refused.Detail),
        var other => IssueEndpoints.Refusal(other, "edit issues in this project"),
    };
}
