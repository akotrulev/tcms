using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Releases;

/// <summary><c>/releases/{releaseId}</c>'s <c>areas</c> and <c>issues/{key}/part</c> (plan 041).</summary>
public static class ReleaseAreaEndpoints
{
    private const string OneRelease = "/releases/{releaseId}";
    private const string MayNotWrite = "You do not have permission to change this project's releases.";

    public static RouteGroupBuilder MapReleaseAreaEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPut(OneRelease + "/areas", SetAsync);
        api.MapPut(OneRelease + "/issues/{key}/part", MoveAsync);
        return api;
    }

    /// <summary>The body is read twice: as the record, and as a node that says which members were sent.</summary>
    internal static async Task<IResult> SetAsync(
        Guid releaseId, JsonElement body, HttpContext http, ReleaseAreaService areas, CancellationToken cancellationToken)
    {
        var sent = new PatchBody(body);
        ReleaseAreaBody input;
        try
        {
            input = sent.As<ReleaseAreaBody>();
        }
        catch (MalformedBodyException)
        {
            return ProblemResults.BadRequest(FieldErrors.One("body", "The request body could not be read as a release area."));
        }

        return Answer(await areas.SetAsync(http.User.UserId(), releaseId, input, sent, cancellationToken));
    }

    internal static async Task<IResult> MoveAsync(
        Guid releaseId,
        string key,
        ReleasePartBody? body,
        HttpContext http,
        ReleaseAreaService areas,
        CancellationToken cancellationToken) =>
        Answer(await areas.MoveAsync(http.User.UserId(), releaseId, key, body, cancellationToken));

    /// <summary>The one mapping of both writes' outcomes.</summary>
    internal static IResult Answer(TrackerGate<ReleaseAreaOutcome> gate) => gate switch
    {
        TrackerGate<ReleaseAreaOutcome>.Allowed allowed => allowed.Value switch
        {
            ReleaseAreaOutcome.Set set => Results.Ok(set.View),
            ReleaseAreaOutcome.Moved moved => Results.Ok(moved.Contents),
            ReleaseAreaOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            ReleaseAreaOutcome.NotCut => ProblemResults.ReleaseNotCut(),
            ReleaseAreaOutcome.Frozen frozen => ProblemResults.ReleaseFrozen(frozen.Detail),
            ReleaseAreaOutcome.NotAReleaseIssue => ProblemResults.NotAReleaseIssue(),
            ReleaseAreaOutcome.NotFound => Results.NotFound(),
            ReleaseAreaOutcome.Stale => ProblemResults.Stale("release"),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<ReleaseAreaOutcome>.Denied => ProblemResults.Forbidden(MayNotWrite),
        _ => Results.NotFound(),
    };
}
