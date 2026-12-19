using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Comments;

/// <summary><c>PUT /issues/{key}/watchers</c> — the Java <c>WatcherController</c>.</summary>
public static class WatcherEndpoints
{
    public static RouteGroupBuilder MapWatcherEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPut("/issues/{key}/watchers", PutAsync);
        return api;
    }

    /// <summary>An absent <c>watching</c> is refused, not defaulted: false would unfollow an issue the caller meant to follow.</summary>
    internal static async Task<IResult> PutAsync(
        string key, WatchBody? body, HttpContext http, WatcherService watchers, CancellationToken cancellationToken) =>
        body?.Watching is { } watching
            ? Answer(await watchers.SetWatchingAsync(http.User.UserId(), key, watching, cancellationToken))
            : ProblemResults.BadRequest(FieldErrors.One("watching", "Say whether you want to follow this issue."));

    internal static IResult Answer(TrackerGate<IReadOnlyList<UserRef>> gate) => gate switch
    {
        TrackerGate<IReadOnlyList<UserRef>>.Allowed allowed => Results.Ok(allowed.Value),
        TrackerGate<IReadOnlyList<UserRef>>.Denied =>
            ProblemResults.Forbidden("You do not have permission to see issues in this project."),
        _ => Results.NotFound(),
    };
}
