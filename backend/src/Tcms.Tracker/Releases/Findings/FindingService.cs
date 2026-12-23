using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Comments;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Runs;
using ReleaseFindingNoteRow = Tcms.Tracker.Persistence.ReleaseFindingNote;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>
/// Reading, recording, completing, assigning, noting and filing findings (plan 046): <c>project:contribute</c>, the writes of a
/// report for a tester, the owner and a change of kind for a person. Its gate and row lock are <see cref="FindingLogService"/>'s
/// too.
/// </summary>
/// <remarks>
/// A recording locks the release row, which a close locks too, so two of them take turns over the next number. Every later
/// write of a finding locks its row and compares <c>row_version</c>. A note and a removed file leave the version as it is:
/// neither answers the new one, so raising it would refuse the caller's own next write.
/// </remarks>
internal sealed partial class FindingService(
    TcmsDbContext db,
    ProjectScope scope,
    FindingReader reader,
    FindingFiles findingFiles,
    SimilarReader similar,
    IssueFiles files,
    CommentService comments,
    IProjectAccess access,
    TrackerAudit audit,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<FindingService> logger)
{
    private const string Contribute = "project:contribute";
    private const string Manage = "project:settings";
    private const int MaxIdempotencyKey = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<FindingAnswer>> ListAsync(
        Guid userId, Guid projectId, FindingListFilter filter, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, Contribute, _ => reader.ListAsync(projectId, filter, cancellationToken), cancellationToken);

    public Task<TrackerGate<FindingAnswer>> ReadAsync(
        Guid userId, Guid releaseId, Guid findingId, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, FindingCaller.Anyone,
            async _ => await db.Set<ReleaseFindingRow>().AsNoTracking()
                    .SingleOrDefaultAsync(row => row.Id == findingId && row.ReleaseId == releaseId, cancellationToken)
                is { } finding
                    ? new FindingAnswer.Read(await reader.ReadAsync(finding, cancellationToken))
                    : new FindingAnswer.NotFound(),
            cancellationToken);

    public Task<TrackerGate<FindingAnswer>> SimilarAsync(
        Guid userId, Guid releaseId, Guid findingId, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, FindingCaller.Anyone,
            async _ => await db.Set<ReleaseFindingRow>().AsNoTracking()
                    .SingleOrDefaultAsync(row => row.Id == findingId && row.ReleaseId == releaseId, cancellationToken)
                is { } finding
                    ? new FindingAnswer.Similar(await similar.ReadAsync(finding, cancellationToken))
                    : new FindingAnswer.NotFound(),
            cancellationToken);

    public Task<TrackerGate<FindingAnswer>> RecordAsync(
        Guid userId, Guid releaseId, FindingReportBody? body, string? idempotencyKey, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, FindingCaller.Tester,
            async release =>
            {
                if (!FindingRules.TryReadReport(body, FindingWrite.Record, out var report, out var refused))
                {
                    return new FindingAnswer.Invalid(refused);
                }

                var intent = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey;
                if (intent?.Length > MaxIdempotencyKey)
                {
                    return new FindingAnswer.Invalid(
                        FieldErrors.One("Idempotency-Key", $"Send a key of at most {MaxIdempotencyKey} characters."));
                }

                return await TracedAsync(
                    userId, release.ProjectId,
                    () => CreateAsync(userId, releaseId, body.RunId.GetValueOrDefault(), report, intent, cancellationToken));
            },
            cancellationToken);

    public Task<TrackerGate<FindingAnswer>> UpdateAsync(
        Guid userId, Guid releaseId, Guid findingId, FindingReportBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, FindingCaller.Tester,
            release => FindingRules.TryReadReport(body, FindingWrite.Replace, out var report, out var refused)
                ? ReplaceAsync(userId, release, findingId, body.RowVersion.GetValueOrDefault(), report, cancellationToken)
                : Task.FromResult<FindingAnswer>(new FindingAnswer.Invalid(refused)),
            cancellationToken);

    public Task<TrackerGate<FindingAnswer>> AssignAsync(
        Guid userId, Guid releaseId, Guid findingId, FindingAssignBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, FindingCaller.Person,
            release => SetOwnerAsync(userId, release, findingId, body, cancellationToken),
            cancellationToken);

    public Task<TrackerGate<FindingAnswer>> NoteAsync(
        Guid userId, Guid releaseId, Guid findingId, FindingNoteBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, FindingCaller.Tester,
            _ => AddNoteAsync(userId, releaseId, findingId, body, cancellationToken),
            cancellationToken);

    public Task<TrackerGate<FindingAnswer>> RemoveFileAsync(
        Guid userId, Guid releaseId, Guid findingId, Guid attachmentId, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, FindingCaller.Tester,
            _ => DeleteFileAsync(userId, releaseId, findingId, attachmentId, cancellationToken),
            cancellationToken);

    /// <summary>The one gate of a finding: the release, then the caller's reach, then their credential, then the permission.</summary>
    internal async Task<TrackerGate<FindingAnswer>> OnReleaseAsync(
        Guid userId,
        Guid releaseId,
        FindingCaller caller,
        Func<ReleaseRow, Task<FindingAnswer>> work,
        CancellationToken cancellationToken)
    {
        if (await ReleaseAsync(releaseId, cancellationToken) is not { } release)
        {
            return new TrackerGate<FindingAnswer>.Unreachable();
        }

        FindingAnswer? refused = caller switch
        {
            FindingCaller.Tester when !RunRules.IsTester(token.Token) => new FindingAnswer.AssistantNotAllowed(),
            FindingCaller.Person when token.Token is not null => new FindingAnswer.PersonRequired(),
            _ => null,
        };
        if (refused is not null)
        {
            return await scope.VisibleAsync(userId, release.ProjectId, cancellationToken) is null
                ? new TrackerGate<FindingAnswer>.Unreachable()
                : new TrackerGate<FindingAnswer>.Allowed(refused);
        }

        return await scope.GatedAsync(userId, release.ProjectId, Contribute, _ => work(release), cancellationToken);
    }

    private async Task<FindingAnswer> TracedAsync(Guid userId, Guid projectId, Func<Task<FindingAnswer>> work)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.FindingCreateSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var answer = await work();
            activity?.SetTag(TelemetryAttributes.Outcome, answer.Name);
            return answer;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>A replayed key is answered before the release's state: a retry after a close still learns what it recorded.</summary>
    private async Task<FindingAnswer> CreateAsync(
        Guid userId,
        Guid releaseId,
        Guid runId,
        FindingContent sent,
        string? intent,
        CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR NO KEY UPDATE", cancellationToken);
        if (await ReleaseAsync(releaseId, cancellationToken) is not { } release)
        {
            return new FindingAnswer.NotFound();
        }

        if (intent is not null
            && await db.Set<ReleaseFindingRow>().AsNoTracking()
                    .SingleOrDefaultAsync(
                        row => row.ReleaseId == releaseId && row.CreatedIdempotencyKey == intent, cancellationToken)
                is { } already)
        {
            return new FindingAnswer.Replayed(await reader.ReadAsync(already, cancellationToken));
        }

        if (FindingRules.RecordRefusal(Enum.Parse<ReleaseStatus>(release.Status), release.Version) is { } frozen)
        {
            return frozen;
        }

        if (await RunAsync(releaseId, runId, cancellationToken) is not { } run)
        {
            return new FindingAnswer.NotFound();
        }

        if (!FindingRules.MayWriteOnRun(token.Token, userId, run.StartedBy))
        {
            return new FindingAnswer.NotYourRun();
        }

        var report = FindingRules.FromRun(sent, run.Environment, run.Build);
        var (refused, foundIn, sameAs) = await ReferencesAsync(release, run.Id, report, held: null, cancellationToken);
        if (refused is not null)
        {
            return refused;
        }

        var last = await db.Set<ReleaseFindingRow>()
            .Where(row => row.ReleaseId == releaseId)
            .MaxAsync(row => (int?)row.Number, cancellationToken);
        var now = time.GetUtcNow();
        var finding = ReleaseFindingRow.Record(
            ids.NewId(), CompanyId, release.ProjectId, release.Id, run.Id, (last ?? 0) + 1, userId, token.Token is not null,
            intent, now);
        finding.Write(report, foundIn, sameAs);
        db.Add(finding);
        audit.Record(
            release.ProjectId, userId, "release.finding_recorded", "release", release.Id,
            new JsonObject { ["findingId"] = finding.Id, ["number"] = finding.Number, ["runId"] = run.Id }, now);
        await db.SaveChangesAsync(cancellationToken);
        if (await ClaimAsync(userId, finding, report.DraftIds, cancellationToken) is { } unclaimed)
        {
            return unclaimed;
        }

        var view = await reader.ReadAsync(finding, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.FindingsAre(TrackerTelemetry.RecordedEvent);
        LogRecorded(finding.Id, finding.Number, release.Id, release.ProjectId);
        return new FindingAnswer.Recorded(view);
    }

    private async Task<FindingAnswer> ReplaceAsync(
        Guid userId,
        ReleaseRow release,
        Guid findingId,
        int rowVersion,
        FindingContent report,
        CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (await LockedAsync(release.Id, findingId, cancellationToken) is not { } finding)
        {
            return new FindingAnswer.NotFound();
        }

        var run = await RunAsync(release.Id, finding.RunId, cancellationToken)
            ?? throw new InvalidOperationException($"Finding {finding.Id} has no run.");
        var stopped = FindingRules.WriterRefusal(finding.Kind, report.Kind, token.Token, userId, run.StartedBy)
            ?? FindingRules.OpenRefusal(finding.Status, finding.RowVersion, rowVersion);
        if (stopped is not null)
        {
            return stopped;
        }

        var ruling = FindingRules.IsRuling(finding.Kind, report.Kind);
        if (ruling && FindingRules.RulingRefusal(report) is { } lacking)
        {
            return new FindingAnswer.Invalid(lacking);
        }

        var (refused, foundIn, sameAs) = await ReferencesAsync(release, run.Id, report, finding, cancellationToken);
        if (refused is not null)
        {
            return refused;
        }

        var now = time.GetUtcNow();
        finding.Write(report, foundIn, sameAs);
        finding.Changed(now);
        if (ruling)
        {
            await RuleAsync(userId, release, finding, report, now, cancellationToken);
        }
        else if (report.Kind == FindingKind.QUESTION)
        {
            finding.Unrule();
        }

        await db.SaveChangesAsync(cancellationToken);
        if (await ClaimAsync(userId, finding, report.DraftIds, cancellationToken) is { } unclaimed)
        {
            return unclaimed;
        }

        var view = await reader.ReadAsync(finding, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogReplaced(finding.Id, finding.RowVersion, ruling);
        return new FindingAnswer.Read(view);
    }

    /// <summary>Who ruled and when, and the ruling on the found-in issue. Nothing is saved.</summary>
    private async Task RuleAsync(
        Guid userId,
        ReleaseRow release,
        ReleaseFindingRow finding,
        FindingContent report,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        finding.Rule(userId, now);
        audit.Record(
            release.ProjectId, userId, "release.finding_ruled", "release", release.Id,
            new JsonObject { ["findingId"] = finding.Id, ["number"] = finding.Number }, now);
        if (await db.LiveIssues().SingleOrDefaultAsync(issue => issue.Id == finding.FoundInIssueId, cancellationToken)
            is not { } foundIn)
        {
            return;
        }

        var stackName = await StackNameAsync(release, cancellationToken);
        await comments.StageAsync(
            userId, release.ProjectId, foundIn,
            FindingRules.RulingComment(finding.Number, stackName, release.Version, report), now, cancellationToken);
    }

    internal Task<string> StackNameAsync(ReleaseRow release, CancellationToken cancellationToken) =>
        db.Set<StackRow>()
            .Where(stack => stack.Id == release.StackId)
            .Select(stack => stack.Name)
            .SingleAsync(cancellationToken);

    private async Task<FindingAnswer> SetOwnerAsync(
        Guid userId, ReleaseRow release, Guid findingId, FindingAssignBody? body, CancellationToken cancellationToken)
    {
        if (body?.RowVersion is not { } rowVersion || rowVersion < 1)
        {
            return new FindingAnswer.Invalid(FieldErrors.One("rowVersion", "Send the rowVersion you read."));
        }

        if (body.OwnerId is { } owner
            && !await access.CanDoAsync(owner, release.ProjectId, Contribute, cancellationToken))
        {
            return new FindingAnswer.Invalid(
                FieldErrors.One("ownerId", "Choose somebody who can work on this project."));
        }

        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (await LockedAsync(release.Id, findingId, cancellationToken) is not { } finding)
        {
            return new FindingAnswer.NotFound();
        }

        if (finding.RowVersion != rowVersion)
        {
            return new FindingAnswer.Changed();
        }

        finding.Assign(body.OwnerId);
        finding.Changed(time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        var view = await reader.ReadAsync(finding, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogAssigned(finding.Id, userId, body.OwnerId);
        return new FindingAnswer.Read(view);
    }

    private async Task<FindingAnswer> AddNoteAsync(
        Guid userId, Guid releaseId, Guid findingId, FindingNoteBody? body, CancellationToken cancellationToken)
    {
        if (!FindingRules.TryReadNote(body, out var text, out var refused))
        {
            return new FindingAnswer.Invalid(refused);
        }

        if (!await db.Set<ReleaseFindingRow>()
                .AnyAsync(row => row.Id == findingId && row.ReleaseId == releaseId, cancellationToken)
            || (body.RunId is { } runId && await RunAsync(releaseId, runId, cancellationToken) is null))
        {
            return new FindingAnswer.NotFound();
        }

        var note = ReleaseFindingNoteRow.Add(
            ids.NewId(), CompanyId, findingId, text, body.RunId, userId, token.Token is not null, time.GetUtcNow());
        db.Add(note);
        await db.SaveChangesAsync(cancellationToken);
        LogNoted(findingId, note.Id);
        return new FindingAnswer.Noted(await reader.NoteAsync(note, cancellationToken));
    }

    /// <summary>The release is held <c>FOR SHARE</c> against a close until the delete commits.</summary>
    private async Task<FindingAnswer> DeleteFileAsync(
        Guid userId, Guid releaseId, Guid findingId, Guid attachmentId, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (await LockedAsync(releaseId, findingId, cancellationToken) is not { } finding
            || await findingFiles.OwnRows(findingId).SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken)
                is not { } file)
        {
            return new FindingAnswer.NotFound();
        }

        var run = await RunAsync(releaseId, finding.RunId, cancellationToken)
            ?? throw new InvalidOperationException($"Finding {finding.Id} has no run.");
        if (!FindingRules.MayWriteOnRun(token.Token, userId, run.StartedBy))
        {
            return new FindingAnswer.NotYourRun();
        }

        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR SHARE", cancellationToken);
        var release = await ReleaseAsync(releaseId, cancellationToken)
            ?? throw new InvalidOperationException($"Finding {finding.Id} has no release.");
        var refusal = FindingRules.RemovalRefusal(
            finding.Status,
            Enum.Parse<ReleaseStatus>(release.Status),
            release.Version,
            IssueAttachmentService.MayRemove(
                file.CreatedBy == userId,
                await access.CanDoAsync(userId, finding.ProjectId, Contribute, cancellationToken),
                await access.CanDoAsync(userId, finding.ProjectId, Manage, cancellationToken)));
        if (refusal is not null)
        {
            return refusal;
        }

        findingFiles.Remove(userId, finding, file);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.FilesRemovedBy(TrackerTelemetry.RemovedReason, 1);
        files.DeleteBytes([file.StorageKey]);
        LogFileRemoved(attachmentId, findingId);
        return new FindingAnswer.FileRemoved();
    }

    /// <summary>
    /// The ids of what the report names, or why one is refused. What the finding already holds is not judged again: an issue
    /// that has since left the release, or a retired test, does not stop the rest being completed.
    /// </summary>
    private async Task<(FindingAnswer? Refused, Guid? FoundIn, Guid? SameAs)> ReferencesAsync(
        ReleaseRow release,
        Guid runId,
        FindingContent report,
        ReleaseFindingRow? held,
        CancellationToken cancellationToken)
    {
        var foundIn = await IssueIdAsync(release.ProjectId, report.FoundInKey, cancellationToken);
        if (report.FoundInKey is not null
            && (foundIn is not { } issue
                || (issue != held?.FoundInIssueId
                    && !(await ReleaseIssues.ReadAsync(db, release, cancellationToken)).AllIds().Contains(issue))))
        {
            return (new FindingAnswer.NotAReleaseIssue(), null, null);
        }

        if (report.TestId is { } test && test != held?.TestId
            && !await db.Set<RunbookRunResultRow>()
                .AnyAsync(result => result.RunId == runId && result.TestId == test, cancellationToken))
        {
            return (new FindingAnswer.NotARunResult(), null, null);
        }

        if (report.StackId is { } stackId && stackId != held?.StackId
            && !await db.Set<StackRow>()
                .AnyAsync(stack => stack.Id == stackId && stack.ProjectId == release.ProjectId, cancellationToken))
        {
            return (
                new FindingAnswer.Invalid(FieldErrors.One("stackId", "Choose one of this project's stacks.")), null, null);
        }

        var sameAs = await IssueIdAsync(release.ProjectId, report.SameAsKey, cancellationToken);
        return report.SameAsKey is not null && sameAs is null
            ? (new FindingAnswer.Invalid(FieldErrors.One("sameAsKey", "Name an issue of this project.")), null, null)
            : (null, foundIn, sameAs);
    }

    private async Task<Guid?> IssueIdAsync(Guid projectId, string? key, CancellationToken cancellationToken) =>
        key is null
            ? null
            : await db.LiveIssues()
                .Where(issue => issue.IssueKey == key && issue.ProjectId == projectId)
                .Select(issue => (Guid?)issue.Id)
                .SingleOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Every draft sent has to be the caller's; a draft named in the steps or in what happened is claimed too, and any other
    /// reference is left as text. Disposing the caller's transaction takes back what a refusal here had claimed.
    /// </summary>
    private async Task<FindingAnswer?> ClaimAsync(
        Guid userId, ReleaseFindingRow finding, IReadOnlyList<Guid> drafts, CancellationToken cancellationToken)
    {
        if (await files.ClaimAsync(
                userId, finding.ProjectId, drafts, AttachmentOwner.Finding, finding.Id, cancellationToken) != drafts.Count)
        {
            return new FindingAnswer.NotYourDraft();
        }

        var named = MarkdownReferences.In(finding.Steps)
            .Concat(MarkdownReferences.In(finding.Actual))
            .Distinct()
            .Except(drafts)
            .ToList();
        await files.ClaimAsync(userId, finding.ProjectId, named, AttachmentOwner.Finding, finding.Id, cancellationToken);
        return await findingFiles.OwnRows(finding.Id).CountAsync(cancellationToken) > FindingRules.MaxFiles
            ? new FindingAnswer.Invalid(FieldErrors.One("draftIds", FindingRules.TooManyFiles))
            : null;
    }

    internal async Task<ReleaseFindingRow?> LockedAsync(Guid releaseId, Guid findingId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM release_finding WHERE id = {findingId} AND release_id = {releaseId} FOR UPDATE",
            cancellationToken);
        return await db.Set<ReleaseFindingRow>()
            .SingleOrDefaultAsync(row => row.Id == findingId && row.ReleaseId == releaseId, cancellationToken);
    }

    private Task<ReleaseRow?> ReleaseAsync(Guid releaseId, CancellationToken cancellationToken) =>
        db.Set<ReleaseRow>().AsNoTracking().SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken);

    private Task<RunbookRunRow?> RunAsync(Guid releaseId, Guid runId, CancellationToken cancellationToken) =>
        db.Set<RunbookRunRow>().AsNoTracking()
            .SingleOrDefaultAsync(run => run.Id == runId && run.ReleaseId == releaseId, cancellationToken);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Recorded finding {FindingId} number {Number} of release {ReleaseId} of project {ProjectId}")]
    private partial void LogRecorded(Guid findingId, int number, Guid releaseId, Guid projectId);

    [LoggerMessage(
        Level = LogLevel.Information, Message = "Replaced the report of finding {FindingId}: version {RowVersion}, ruled {Ruled}")]
    private partial void LogReplaced(Guid findingId, int rowVersion, bool ruled);

    [LoggerMessage(Level = LogLevel.Information, Message = "Finding {FindingId} assigned by {UserId} to {OwnerId}")]
    private partial void LogAssigned(Guid findingId, Guid userId, Guid? ownerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Finding {FindingId} took note {NoteId}")]
    private partial void LogNoted(Guid findingId, Guid noteId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed file {AttachmentId} of finding {FindingId}")]
    private partial void LogFileRemoved(Guid attachmentId, Guid findingId);
}
