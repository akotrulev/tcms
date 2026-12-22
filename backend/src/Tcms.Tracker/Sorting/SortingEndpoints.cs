using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Sorting;

/// <summary>Plan 040's sorting operations. Confirm is for signed-in people; a request carrying a token is 403.</summary>
public static class SortingEndpoints
{
    public static RouteGroupBuilder MapSortingEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/issues/{key}/sorting/confirm", ConfirmAsync);
        return api;
    }

    internal static async Task<IResult> ConfirmAsync(
        string key, HttpContext http, IssueWriteService writes, CancellationToken cancellationToken) =>
        await writes.ConfirmSortingAsync(http.User.UserId(), key, cancellationToken) switch
        {
            IssueWrite.Updated updated => Results.Ok(updated.View),
            var refused => IssueEndpoints.Refusal(refused, "confirm sorted values in this project"),
        };
}
