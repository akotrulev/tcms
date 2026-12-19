using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>/projects/{projectId}/releases</c>, <c>/releases/{releaseId}</c> and its <c>publish</c> — the Java <c>ReleaseController</c>.
/// Managing releases and marking one released are two permissions, so two forbidden sentences.
/// </summary>
public static class ReleaseEndpoints
{
    private const string Releases = "/projects/{projectId}/releases";
    private const string OneRelease = "/releases/{releaseId}";
    private const string MayNotRead = "You do not have permission to read this project's releases.";
    private const string MayNotManage = "You do not have permission to manage this project's releases.";
    private const string MayNotPublish = "You do not have permission to mark a release released.";

    public static RouteGroupBuilder MapReleaseEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Releases, ListAsync);
        api.MapPost(Releases, CreateAsync);
        api.MapGet(OneRelease, GetAsync);
        api.MapPatch(OneRelease, UpdateAsync);
        api.MapDelete(OneRelease, DeleteAsync);
        api.MapPost(OneRelease + "/publish", PublishAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, IReleaseService releases, CancellationToken cancellationToken) =>
        Read(await releases.ListAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> GetAsync(
        Guid releaseId, HttpContext http, IReleaseService releases, CancellationToken cancellationToken) =>
        Read(await releases.GetAsync(http.User.UserId(), releaseId, cancellationToken));

    internal static async Task<IResult> CreateAsync(
        Guid projectId, ReleaseBody body, HttpContext http, IReleaseService releases, CancellationToken cancellationToken)
    {
        var input = new ReleaseInput(body.Description, Instant.Day(body.TargetDate), ReleaseRules.VersionOf(body.Version));
        var gate = await releases.CreateAsync(http.User.UserId(), projectId, input, cancellationToken);
        return Written(gate, MayNotManage, view => Results.Created($"/api/v1/releases/{view.Id}", view));
    }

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
        return Written(gate, MayNotManage, Results.Ok);
    }

    internal static async Task<IResult> DeleteAsync(
        Guid releaseId, HttpContext http, IReleaseService releases, CancellationToken cancellationToken) =>
        Written(await releases.DeleteAsync(http.User.UserId(), releaseId, cancellationToken), MayNotManage, Results.Ok);

    internal static async Task<IResult> PublishAsync(
        Guid releaseId, HttpContext http, IReleaseService releases, CancellationToken cancellationToken) =>
        Written(await releases.PublishAsync(http.User.UserId(), releaseId, cancellationToken), MayNotPublish, Results.Ok);

    private static IResult Read<T>(TrackerGate<T> gate) => gate switch
    {
        TrackerGate<T>.Allowed allowed => Results.Ok(allowed.Value),
        TrackerGate<T>.Denied => ProblemResults.Forbidden(MayNotRead),
        _ => Results.NotFound(),
    };

    /// <summary>The one mapping of the four writes' outcomes.</summary>
    /// <param name="written">What a stored release answers.</param>
    private static IResult Written(TrackerGate<ReleaseOutcome> gate, string forbidden, Func<Release, IResult> written) =>
        gate switch
        {
            TrackerGate<ReleaseOutcome>.Allowed allowed => allowed.Value switch
            {
                ReleaseOutcome.Written stored => written(stored.View),
                ReleaseOutcome.Deleted => Results.NoContent(),
                ReleaseOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
                ReleaseOutcome.Duplicate taken => ProblemResults.Conflict(
                    "That release already exists",
                    $"This project already has a release called {taken.Version}. Versions are matched without regard to case, so "
                    + "two that differ only in capitals would be one version twice. A version shipped from another project is a "
                    + "separate release and is not affected."),
                ReleaseOutcome.Stale => ProblemResults.Stale("release"),
                var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
            },
            TrackerGate<ReleaseOutcome>.Denied => ProblemResults.Forbidden(forbidden),
            _ => Results.NotFound(),
        };
}
