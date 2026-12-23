using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>A release's runbook runs, their results and their files (plan 045).</summary>
public static class RunEndpoints
{
    private const string Runs = "/releases/{releaseId}/runbook-runs";
    private const string OneRun = Runs + "/{runId}";
    private const string File = OneRun + "/attachments/{attachmentId}";
    private const string MayNotUse = "You do not have permission to run this project's runbooks.";
    private const string NotStarter = "Only whoever started a run reports to it.";

    public static RouteGroupBuilder MapRunbookRunEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Runs, ListAsync);
        api.MapPost(Runs, StartAsync);
        api.MapGet(OneRun, ReadAsync);
        api.MapPut(OneRun + "/results/{testId}", ReportAsync);
        api.MapPost(OneRun + "/finish", FinishAsync);
        api.MapPut(OneRun + "/assumptions/{assumptionId}", ConfirmAsync);
        api.MapGet(File + "/content", ContentAsync);
        api.MapDelete(File, RemoveAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid releaseId, Guid? areaId, int? part, HttpContext http, RunService runs, CancellationToken cancellationToken) =>
        Answer(await runs.ListAsync(http.User.UserId(), releaseId, areaId, part, cancellationToken));

    internal static async Task<IResult> StartAsync(
        Guid releaseId, RunStartBody? body, HttpContext http, RunService runs, CancellationToken cancellationToken) =>
        Answer(await runs.StartAsync(http.User.UserId(), releaseId, body, cancellationToken));

    internal static async Task<IResult> ReadAsync(
        Guid releaseId, Guid runId, HttpContext http, RunService runs, CancellationToken cancellationToken) =>
        Answer(await runs.ReadAsync(http.User.UserId(), releaseId, runId, cancellationToken));

    internal static async Task<IResult> ReportAsync(
        Guid releaseId,
        Guid runId,
        Guid testId,
        RunResultBody? body,
        HttpContext http,
        RunService runs,
        CancellationToken cancellationToken) =>
        Answer(await runs.ReportAsync(http.User.UserId(), releaseId, runId, testId, body, cancellationToken));

    internal static async Task<IResult> FinishAsync(
        Guid releaseId, Guid runId, RunFinishBody? body, HttpContext http, RunFinishService runs,
        CancellationToken cancellationToken) =>
        Answer(await runs.FinishAsync(http.User.UserId(), releaseId, runId, body, cancellationToken));

    internal static async Task<IResult> ConfirmAsync(
        Guid releaseId,
        Guid runId,
        Guid assumptionId,
        RunAssumptionBody? body,
        HttpContext http,
        RunFinishService runs,
        CancellationToken cancellationToken) =>
        Answer(await runs.ConfirmAsync(http.User.UserId(), releaseId, runId, assumptionId, body, cancellationToken));

    internal static async Task<IResult> ContentAsync(
        Guid releaseId,
        Guid runId,
        Guid attachmentId,
        HttpContext http,
        RunFiles files,
        CancellationToken cancellationToken) =>
        await files.OpenAsync(http.User.UserId(), releaseId, runId, attachmentId, cancellationToken) is { } download
            ? IssueAttachmentEndpoints.Serve(http, download)
            : Results.NotFound();

    internal static async Task<IResult> RemoveAsync(
        Guid releaseId,
        Guid runId,
        Guid attachmentId,
        HttpContext http,
        RunFiles files,
        CancellationToken cancellationToken) =>
        IssueAttachmentEndpoints.Answer(
            await files.RemoveAsync(http.User.UserId(), releaseId, runId, attachmentId, cancellationToken));

    /// <summary>The one mapping of a run's outcomes.</summary>
    internal static IResult Answer(TrackerGate<RunbookRunOutcome> gate) => gate switch
    {
        TrackerGate<RunbookRunOutcome>.Allowed allowed => allowed.Value switch
        {
            RunbookRunOutcome.Listed listed => Results.Ok(listed.Runs),
            RunbookRunOutcome.Read read => Results.Ok(read.Run),
            RunbookRunOutcome.Started started => Results.Created((string?)null, started.Run),
            RunbookRunOutcome.Reported reported => Results.Ok(reported.Result),
            RunbookRunOutcome.Finished finished => Results.Ok(finished.Run),
            RunbookRunOutcome.Confirmed confirmed => Results.Ok(confirmed.Assumption),
            RunbookRunOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            RunbookRunOutcome.NotAReleaseIssue => ProblemResults.NotAReleaseIssue(),
            RunbookRunOutcome.PersonRequired => ProblemResults.PersonRequired(),
            RunbookRunOutcome.Stale => ProblemResults.Stale("issue"),
            RunbookRunOutcome.NotCut => ProblemResults.ReleaseNotCut(),
            RunbookRunOutcome.Frozen frozen => ProblemResults.ReleaseFrozen(frozen.Detail),
            RunbookRunOutcome.AreaOwned owned => ProblemResults.AreaOwned(owned.Detail),
            RunbookRunOutcome.AssistantNotAllowed => ProblemResults.AssistantNotAllowed(),
            RunbookRunOutcome.NotStarter => ProblemResults.Forbidden(NotStarter),
            RunbookRunOutcome.RunFinished => ProblemResults.RunFinished(),
            RunbookRunOutcome.NotARunbookTest => ProblemResults.NotARunbookTest(),
            RunbookRunOutcome.NotYourDraft => ProblemResults.NotYourDraft(),
            RunbookRunOutcome.NotFound => Results.NotFound(),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<RunbookRunOutcome>.Denied => ProblemResults.Forbidden(MayNotUse),
        _ => Results.NotFound(),
    };
}
