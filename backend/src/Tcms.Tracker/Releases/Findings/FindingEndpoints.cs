using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>A project's findings, and one finding with its owner, notes, files, log and close (plan 046).</summary>
public static class FindingEndpoints
{
    private const string OfProject = "/projects/{projectId}/findings";
    private const string OfRelease = "/releases/{releaseId}/findings";
    private const string One = OfRelease + "/{findingId}";
    private const string File = One + "/attachments/{attachmentId}";
    private const string MayNotUse = "You do not have permission to work on this project's findings.";
    private const string MayNotLog = "Logging a finding writes an issue, which you do not have permission to do.";
    private const string NotYourRun = "A token records and edits findings only on runs its own person started.";
    private const string NotYourFile = "Only whoever uploaded a file, or somebody who manages the project, removes it.";

    public static RouteGroupBuilder MapFindingEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(OfProject, ListAsync);
        api.MapPost(OfRelease, RecordAsync);
        api.MapGet(One, ReadAsync);
        api.MapPut(One, UpdateAsync);
        api.MapPut(One + "/owner", AssignAsync);
        api.MapPost(One + "/notes", NoteAsync);
        api.MapGet(File + "/content", ContentAsync);
        api.MapDelete(File, RemoveFileAsync);
        api.MapGet(One + "/similar", SimilarAsync);
        api.MapPost(One + "/log", LogAsync);
        api.MapPut(One + "/closure", CloseAsync);
        api.MapDelete(One + "/closure", ReopenAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId,
        Guid? releaseId,
        Guid? areaId,
        bool? noArea,
        string? status,
        string? kind,
        Guid? ownerId,
        bool? unowned,
        Guid? stackId,
        string? issueKey,
        int? page,
        int? size,
        HttpContext http,
        FindingService findings,
        CancellationToken cancellationToken) =>
        Answer(await findings.ListAsync(
            http.User.UserId(), projectId,
            new FindingListFilter(releaseId, areaId, noArea, status, kind, ownerId, unowned, stackId, issueKey, page, size),
            cancellationToken));

    internal static async Task<IResult> RecordAsync(
        Guid releaseId,
        FindingReportBody? body,
        HttpContext http,
        FindingService findings,
        CancellationToken cancellationToken)
    {
        var key = http.Request.Headers["Idempotency-Key"].ToString();
        return Answer(await findings.RecordAsync(
            http.User.UserId(), releaseId, body, key.Length == 0 ? null : key, cancellationToken));
    }

    internal static async Task<IResult> ReadAsync(
        Guid releaseId, Guid findingId, HttpContext http, FindingService findings, CancellationToken cancellationToken) =>
        Answer(await findings.ReadAsync(http.User.UserId(), releaseId, findingId, cancellationToken));

    internal static async Task<IResult> UpdateAsync(
        Guid releaseId,
        Guid findingId,
        FindingReportBody? body,
        HttpContext http,
        FindingService findings,
        CancellationToken cancellationToken) =>
        Answer(await findings.UpdateAsync(http.User.UserId(), releaseId, findingId, body, cancellationToken));

    internal static async Task<IResult> AssignAsync(
        Guid releaseId,
        Guid findingId,
        FindingAssignBody? body,
        HttpContext http,
        FindingService findings,
        CancellationToken cancellationToken) =>
        Answer(await findings.AssignAsync(http.User.UserId(), releaseId, findingId, body, cancellationToken));

    internal static async Task<IResult> NoteAsync(
        Guid releaseId,
        Guid findingId,
        FindingNoteBody? body,
        HttpContext http,
        FindingService findings,
        CancellationToken cancellationToken) =>
        Answer(await findings.NoteAsync(http.User.UserId(), releaseId, findingId, body, cancellationToken));

    internal static async Task<IResult> ContentAsync(
        Guid releaseId,
        Guid findingId,
        Guid attachmentId,
        HttpContext http,
        FindingFiles files,
        CancellationToken cancellationToken) =>
        await files.OpenAsync(http.User.UserId(), releaseId, findingId, attachmentId, cancellationToken) is { } download
            ? IssueAttachmentEndpoints.Serve(http, download)
            : Results.NotFound();

    internal static async Task<IResult> RemoveFileAsync(
        Guid releaseId,
        Guid findingId,
        Guid attachmentId,
        HttpContext http,
        FindingService findings,
        CancellationToken cancellationToken) =>
        Answer(await findings.RemoveFileAsync(http.User.UserId(), releaseId, findingId, attachmentId, cancellationToken));

    internal static async Task<IResult> SimilarAsync(
        Guid releaseId, Guid findingId, HttpContext http, FindingService findings, CancellationToken cancellationToken) =>
        Answer(await findings.SimilarAsync(http.User.UserId(), releaseId, findingId, cancellationToken));

    internal static async Task<IResult> LogAsync(
        Guid releaseId,
        Guid findingId,
        FindingLogBody? body,
        HttpContext http,
        FindingLogService logging,
        CancellationToken cancellationToken) =>
        Answer(await logging.LogAsync(http.User.UserId(), releaseId, findingId, body, cancellationToken));

    internal static async Task<IResult> CloseAsync(
        Guid releaseId,
        Guid findingId,
        FindingClosureBody? body,
        HttpContext http,
        FindingLogService logging,
        CancellationToken cancellationToken) =>
        Answer(await logging.CloseAsync(http.User.UserId(), releaseId, findingId, body, cancellationToken));

    internal static async Task<IResult> ReopenAsync(
        Guid releaseId,
        Guid findingId,
        int? rowVersion,
        HttpContext http,
        FindingLogService logging,
        CancellationToken cancellationToken) =>
        Answer(await logging.ReopenAsync(http.User.UserId(), releaseId, findingId, rowVersion, cancellationToken));

    /// <summary>The one mapping of a finding's answers.</summary>
    internal static IResult Answer(TrackerGate<FindingAnswer> gate) => gate switch
    {
        TrackerGate<FindingAnswer>.Allowed allowed => allowed.Value switch
        {
            FindingAnswer.Listed listed => Results.Ok(listed.Page),
            FindingAnswer.Read read => Results.Ok(read.View),
            FindingAnswer.Recorded recorded => Results.Created(
                $"/api/v1/releases/{recorded.View.ReleaseId:D}/findings/{recorded.View.Id:D}", recorded.View),
            FindingAnswer.Replayed replayed => Results.Ok(replayed.View),
            FindingAnswer.Noted noted => Results.Created((string?)null, noted.Note),
            FindingAnswer.FileRemoved => Results.NoContent(),
            FindingAnswer.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            FindingAnswer.NotCut => ProblemResults.ReleaseNotCut(),
            FindingAnswer.Frozen frozen => ProblemResults.ReleaseFrozen(frozen.Detail),
            FindingAnswer.AssistantNotAllowed => ProblemResults.FindingAssistantNotAllowed(),
            FindingAnswer.PersonRequired => ProblemResults.PersonRequired(),
            FindingAnswer.NotYourRun => ProblemResults.Forbidden(NotYourRun),
            FindingAnswer.NotYourFile => ProblemResults.Forbidden(NotYourFile),
            FindingAnswer.NotAReleaseIssue => ProblemResults.NotAnIssueOfTheRelease(),
            FindingAnswer.NotARunResult => ProblemResults.NotARunResult(),
            FindingAnswer.NotYourDraft => ProblemResults.NotYourDraft(),
            FindingAnswer.Changed => ProblemResults.FindingChanged(),
            FindingAnswer.NotOpen => ProblemResults.FindingNotOpen(),
            FindingAnswer.Logged => ProblemResults.FindingLogged(),
            FindingAnswer.Similar similar => Results.Ok(similar.Found),
            FindingAnswer.Question => ProblemResults.FindingQuestion(),
            FindingAnswer.Incomplete incomplete => ProblemResults.FindingIncomplete(incomplete.Detail),
            FindingAnswer.NotReturnable => ProblemResults.FindingNotReturnable(),
            FindingAnswer.IssueNotOpen => ProblemResults.FindingIssueNotOpen(),
            FindingAnswer.NotADuplicateTarget => ProblemResults.NotADuplicateTarget(),
            FindingAnswer.CheckChanged => ProblemResults.CheckChanged(),
            FindingAnswer.IssueStale => ProblemResults.Stale("issue"),
            FindingAnswer.MayNotWriteIssues => ProblemResults.Forbidden(MayNotLog),
            FindingAnswer.NotFound => Results.NotFound(),
            var answer => throw new InvalidOperationException($"{answer.GetType().Name} has no answer."),
        },
        TrackerGate<FindingAnswer>.Denied => ProblemResults.Forbidden(MayNotUse),
        _ => Results.NotFound(),
    };
}
