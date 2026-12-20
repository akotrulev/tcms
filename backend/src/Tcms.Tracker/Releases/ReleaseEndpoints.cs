using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>/projects/{projectId}/releases</c> and <c>/releases/{releaseId}</c> — the Java <c>ReleaseController</c>. A release is made
/// with its stack and closed by cutting, so there is no create, delete or publish (plan 036 D9).
/// </summary>
public static class ReleaseEndpoints
{
    private const string Releases = "/projects/{projectId}/releases";
    private const string OneRelease = "/releases/{releaseId}";
    private const string MayNotRead = "You do not have permission to read this project's releases.";
    private const string MayNotManage = "You do not have permission to manage this project's releases.";

    public static RouteGroupBuilder MapReleaseEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Releases, ListAsync);
        api.MapGet(OneRelease, GetAsync);
        api.MapPatch(OneRelease, UpdateAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, IReleaseService releases, CancellationToken cancellationToken) =>
        Read(await releases.ListAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> GetAsync(
        Guid releaseId, HttpContext http, IReleaseService releases, CancellationToken cancellationToken) =>
        Read(await releases.GetAsync(http.User.UserId(), releaseId, cancellationToken));

    /// <summary>The body is read twice: as the record, and as a node that says which members were sent.</summary>
    internal static async Task<IResult> UpdateAsync(
        Guid releaseId, JsonElement body, HttpContext http, IReleaseService releases, CancellationToken cancellationToken)
    {
        var patch = new PatchBody(body);
        ReleaseBody sent;
        try
        {
            sent = patch.As<ReleaseBody>();
        }
        catch (MalformedBodyException)
        {
            return ProblemResults.BadRequest(FieldErrors.One("body", "The request body could not be read as a release."));
        }

        var request = new ReleaseUpdate(sent.Description, Instant.Day(sent.TargetDate), sent.Version);
        var gate = await releases.UpdateAsync(http.User.UserId(), releaseId, request, patch, cancellationToken);
        return Written(gate);
    }

    private static IResult Read<T>(TrackerGate<T> gate) => gate switch
    {
        TrackerGate<T>.Allowed allowed => Results.Ok(allowed.Value),
        TrackerGate<T>.Denied => ProblemResults.Forbidden(MayNotRead),
        _ => Results.NotFound(),
    };

    /// <summary>The one mapping of the write's outcomes.</summary>
    private static IResult Written(TrackerGate<ReleaseOutcome> gate) =>
        gate switch
        {
            TrackerGate<ReleaseOutcome>.Allowed allowed => allowed.Value switch
            {
                ReleaseOutcome.Written stored => Results.Ok(stored.View),
                ReleaseOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
                ReleaseOutcome.Duplicate taken => ProblemResults.Conflict(
                    "That release already exists",
                    $"This stack already has a release called {taken.Version}. Versions are matched without regard to case, so "
                    + "two that differ only in capitals would be one version twice. The same version in another stack is a "
                    + "separate release and is not affected."),
                ReleaseOutcome.Stale => ProblemResults.Stale("release"),
                var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
            },
            TrackerGate<ReleaseOutcome>.Denied => ProblemResults.Forbidden(MayNotManage),
            _ => Results.NotFound(),
        };
}
