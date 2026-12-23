using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;

namespace Tcms.Assist;

/// <summary>
/// <c>requestRefinement</c> (plan 048). It answers <c>409 assist-disabled</c> with AI off, not the <c>404</c> of this
/// module's other operations: the issue exists and the refinement around it still works.
/// </summary>
public static class RefinementRequestEndpoints
{
    private const string Route = "/issues/{key}/refinement/request";

    public static RouteGroupBuilder MapRefinementRequestEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Route, RequestAsync);
        return api;
    }

    internal static async Task<IResult> RequestAsync(
        string key,
        RefinementRequestInput body,
        HttpContext http,
        RefinableIssues issues,
        RefinementRequests requests,
        CancellationToken cancellationToken) =>
        await requests.AskAsync(
            http.User.UserId(), await issues.FindAsync(key, cancellationToken), body.Note, cancellationToken);
}
