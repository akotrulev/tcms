using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>/releases/{releaseId}</c>'s <c>production</c>, <c>close</c> and <c>smoke-tests</c> with their files (plan 043).
/// </summary>
public static class ReleaseStepEndpoints
{
    private const string OneRelease = "/releases/{releaseId}";
    private const string SmokeTests = OneRelease + "/smoke-tests";
    private const string SmokeFile = SmokeTests + "/{checkId:guid}/attachments/{attachmentId:guid}";
    private const string MayNot = "You do not have permission to change this project's releases.";

    public static RouteGroupBuilder MapReleaseStepEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPut(OneRelease + "/production", MarkAsync);
        api.MapDelete(OneRelease + "/production", UnmarkAsync);
        api.MapPost(OneRelease + "/close", CloseAsync);
        api.MapGet(SmokeTests, ListAsync);
        api.MapPost(SmokeTests, RecordAsync);
        api.MapGet(SmokeFile + "/content", FileAsync);
        api.MapDelete(SmokeFile, RemoveFileAsync);
        return api;
    }

    internal static async Task<IResult> MarkAsync(
        Guid releaseId, ReleaseStepBody? body, HttpContext http, ReleaseStepService steps, CancellationToken cancellationToken) =>
        Answer(await steps.MarkAsync(http.User.UserId(), releaseId, body, cancellationToken));

    internal static async Task<IResult> UnmarkAsync(
        Guid releaseId, HttpContext http, ReleaseStepService steps, CancellationToken cancellationToken) =>
        Answer(await steps.UnmarkAsync(http.User.UserId(), releaseId, cancellationToken));

    internal static async Task<IResult> CloseAsync(
        Guid releaseId, ReleaseStepBody? body, HttpContext http, ReleaseStepService steps, CancellationToken cancellationToken) =>
        Answer(await steps.CloseAsync(http.User.UserId(), releaseId, body, cancellationToken));

    internal static async Task<IResult> ListAsync(
        Guid releaseId, HttpContext http, SmokeTestService smokeTests, CancellationToken cancellationToken) =>
        Answer(await smokeTests.ListAsync(http.User.UserId(), releaseId, cancellationToken));

    internal static async Task<IResult> RecordAsync(
        Guid releaseId, SmokeTestBody? body, HttpContext http, SmokeTestService smokeTests, CancellationToken cancellationToken) =>
        Answer(await smokeTests.RecordAsync(http.User.UserId(), releaseId, body, cancellationToken));

    internal static async Task<IResult> FileAsync(
        Guid releaseId,
        Guid checkId,
        Guid attachmentId,
        HttpContext http,
        SmokeTestService smokeTests,
        CancellationToken cancellationToken) =>
        await smokeTests.OpenFileAsync(http.User.UserId(), releaseId, checkId, attachmentId, cancellationToken) is { } download
            ? IssueAttachmentEndpoints.Serve(http, download)
            : Results.NotFound();

    internal static async Task<IResult> RemoveFileAsync(
        Guid releaseId,
        Guid checkId,
        Guid attachmentId,
        HttpContext http,
        SmokeTestService smokeTests,
        CancellationToken cancellationToken) =>
        IssueAttachmentEndpoints.Answer(
            await smokeTests.RemoveFileAsync(http.User.UserId(), releaseId, checkId, attachmentId, cancellationToken));

    /// <summary>The one mapping of the steps' and the smoke tests' outcomes.</summary>
    internal static IResult Answer(TrackerGate<ReleaseStepOutcome> gate) => gate switch
    {
        TrackerGate<ReleaseStepOutcome>.Allowed allowed => allowed.Value switch
        {
            ReleaseStepOutcome.Stepped stepped => Results.Ok(stepped.Result),
            ReleaseStepOutcome.Unmarked unmarked => Results.Ok(unmarked.Contents),
            ReleaseStepOutcome.Recorded recorded => Results.Created((string?)null, recorded.View),
            ReleaseStepOutcome.Listed listed => Results.Ok(listed.SmokeTests),
            ReleaseStepOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            ReleaseStepOutcome.PersonRequired => ProblemResults.PersonRequired(),
            ReleaseStepOutcome.Refused { Release: null } refused => Refusal(refused.Reason),
            ReleaseStepOutcome.Refused refused => Refusal(refused.Reason).About(refused.Release),
            ReleaseStepOutcome.NotFound => Results.NotFound(),
            ReleaseStepOutcome.Stale => ProblemResults.Stale("release"),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<ReleaseStepOutcome>.Denied => ProblemResults.Forbidden(MayNot),
        _ => Results.NotFound(),
    };

    private static ProblemResult Refusal(StepRefusal reason) => reason switch
    {
        StepRefusal.NotCut => ProblemResults.ReleaseNotCut(),
        StepRefusal.Frozen frozen => ProblemResults.ReleaseFrozen($"Release {frozen.Version} is closed, so it no longer changes."),
        StepRefusal.AlreadyInProduction => ProblemResults.ReleaseAlreadyInProduction(),
        StepRefusal.NotInProduction => ProblemResults.ReleaseNotInProduction(),
        StepRefusal.SmokeNotPassed => ProblemResults.ReleaseSmokeNotPassed(),
        StepRefusal.MustTestUnpassed unpassed => ProblemResults.ReleaseMustTestUnpassed(string.Join(", ", unpassed.Keys)),
        StepRefusal.Changed => ProblemResults.ReleaseStepChanged(),
        StepRefusal.NeedsUnmet unmet => ProblemResults.ReleaseStepNeedsUnmet(
            string.Join(", ", unmet.Pairs.Select(pair => $"{pair.Key} needs {pair.NeedsKey}"))),
        StepRefusal.CheckChanged => ProblemResults.SmokeTestChanged(),
        _ => throw new InvalidOperationException($"{reason.GetType().Name} has no answer."),
    };
}
