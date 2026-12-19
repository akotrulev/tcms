using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Integration.Tracker;

/// <summary>
/// The caller's own tracker connections — the Java <c>TrackerIdentityController</c>. No permission gates them: they are the
/// caller's, and another person's is a bodiless 404.
/// </summary>
public static class TrackerIdentityEndpoints
{
    private const string Identities = "/me/tracker-identities";
    private const string Identity = Identities + "/{identityId:guid}";

    public static RouteGroupBuilder MapTrackerIdentityEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Identities, ListAsync);
        api.MapPost(Identities, ConnectAsync);
        api.MapDelete(Identity, DisconnectAsync);
        api.MapPost(Identity + "/test", TestAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        HttpContext http, TrackerIdentityService identities, CancellationToken cancellationToken) =>
        Results.Ok(await identities.ListAsync(http.User.UserId(), cancellationToken));

    /// <summary>201 for a new connection, 200 for a rotated one.</summary>
    internal static async Task<IResult> ConnectAsync(
        TrackerIdentityBody body, HttpContext http, TrackerIdentityService identities, CancellationToken cancellationToken) =>
        await identities.ConnectAsync(http.User.UserId(), body, cancellationToken) switch
        {
            TrackerIdentityWrite.Connected { Created: true } connected => Results.Created(
                $"/api/v1/me/tracker-identities/{connected.View.Id:D}", connected.View),
            var other => Render(other),
        };

    internal static async Task<IResult> DisconnectAsync(
        Guid identityId, HttpContext http, TrackerIdentityService identities, CancellationToken cancellationToken) =>
        Render(await identities.DisconnectAsync(http.User.UserId(), identityId, cancellationToken));

    internal static async Task<IResult> TestAsync(
        Guid identityId, HttpContext http, TrackerIdentityService identities, CancellationToken cancellationToken) =>
        Render(await identities.TestAsync(http.User.UserId(), identityId, cancellationToken));

    internal static IResult Render(TrackerIdentityWrite outcome) => outcome switch
    {
        TrackerIdentityWrite.Connected connected => Results.Ok(connected.View),
        TrackerIdentityWrite.Disconnected => Results.NoContent(),
        TrackerIdentityWrite.Checked done => Results.Ok(done.Check),
        TrackerIdentityWrite.NotFound => Results.NotFound(),
        TrackerIdentityWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        TrackerIdentityWrite.Stale => ProblemResults.Stale("connection"),
        _ => throw new InvalidOperationException($"An unmapped identity outcome: {outcome.GetType().Name}."),
    };
}
