using System.Diagnostics;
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
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>
/// Verifying a finding, which is logging it, and closing or reopening one (plan 046): a signed-in person with
/// <c>project:contribute</c>, and <c>issue:write</c> to log.
/// </summary>
/// <remarks>
/// Each write is one transaction holding the finding's row, so of two at once the second reads what the first left. The issue,
/// the verdict and the comment are written by the services that write any other, inside that transaction (D5).
/// </remarks>
internal sealed partial class FindingLogService(
    TcmsDbContext db,
    ProjectScope scope,
    FindingService findings,
    FindingReader reader,
    FindingFiles findingFiles,
    IssueWriteService issues,
    TestVerdictService verdicts,
    CommentService comments,
    IProjectClassification classification,
    AfterCommit afterCommit,
    TrackerAudit audit,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<FindingLogService> logger)
{
    private const string WriteIssue = "issue:write";

    public Task<TrackerGate<FindingAnswer>> LogAsync(
        Guid userId, Guid releaseId, Guid findingId, FindingLogBody? body, CancellationToken cancellationToken) =>
        findings.OnReleaseAsync(
            userId, releaseId, FindingCaller.Person,
            release => FindingRules.TryReadLog(body, out var log, out var refused)
                ? TracedAsync(userId, release, findingId, () => VerifyAsync(userId, release, findingId, log, cancellationToken))
                : Task.FromResult<FindingAnswer>(new FindingAnswer.Invalid(refused)),
            cancellationToken);

    public Task<TrackerGate<FindingAnswer>> CloseAsync(
        Guid userId, Guid releaseId, Guid findingId, FindingClosureBody? body, CancellationToken cancellationToken) =>
        findings.OnReleaseAsync(
            userId, releaseId, FindingCaller.Person,
            release => FindingRules.TryReadClosure(body, out var closing, out var refused)
                ? ShutAsync(userId, release, findingId, closing, cancellationToken)
                : Task.FromResult<FindingAnswer>(new FindingAnswer.Invalid(refused)),
            cancellationToken);

    public Task<TrackerGate<FindingAnswer>> ReopenAsync(
        Guid userId, Guid releaseId, Guid findingId, int? rowVersion, CancellationToken cancellationToken) =>
        findings.OnReleaseAsync(
            userId, releaseId, FindingCaller.Person,
            release => rowVersion is { } read && read >= 1
                ? OpenAgainAsync(userId, release, findingId, read, cancellationToken)
                : Task.FromResult<FindingAnswer>(
                    new FindingAnswer.Invalid(FieldErrors.One("rowVersion", "Send the rowVersion you read."))),
            cancellationToken);

    private async Task<FindingAnswer> TracedAsync(
        Guid userId, ReleaseRow release, Guid findingId, Func<Task<FindingAnswer>> work)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.FindingLogSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, release.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, release.ProjectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, release.Id);
        activity?.SetTag(TrackerTelemetry.FindingTag, findingId);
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

    private async Task<FindingAnswer> VerifyAsync(
        Guid userId, ReleaseRow release, Guid findingId, FindingLogging log, CancellationToken cancellationToken)
    {
        if (await scope.GateAsync(userId, release.ProjectId, WriteIssue, cancellationToken)
            is not TrackerGate<ProjectEntity>.Allowed { Value: var project })
        {
            return new FindingAnswer.MayNotWriteIssues();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await findings.LockedAsync(release.Id, findingId, cancellationToken) is not { } finding)
        {
            return new FindingAnswer.NotFound();
        }

        var files = (await findingFiles.OfAsync([finding], cancellationToken))[finding.Id].ToList();
        if (FindingRules.LogRefusal(
                finding.Status, finding.RowVersion, log.RowVersion, finding.Kind,
                FindingRules.Missing(finding, files.Count > 0)) is { } refused)
        {
            LogRefused(finding.Id, log.Outcome, refused.Name);
            return refused;
        }

        var foundIn = await db.LiveIssues()
            .SingleOrDefaultAsync(issue => issue.Id == finding.FoundInIssueId, cancellationToken);
        var (stopped, logged) = log.Outcome switch
        {
            FindingOutcome.NEW_BUG => await CreateBugAsync(
                userId, project, release, finding, foundIn, files, log, cancellationToken),
            FindingOutcome.RETURNED => await ReturnAsync(
                userId, project, release, finding, foundIn, log, cancellationToken),
            FindingOutcome.EXISTING => await AddToAsync(
                userId, project, release, finding, foundIn, files, log, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(log), log.Outcome, null),
        };
        if (stopped is not null)
        {
            LogRefused(finding.Id, log.Outcome, stopped.Name);
            return stopped;
        }

        var target = logged ?? throw new InvalidOperationException($"Logging finding {finding.Id} named no issue.");
        var now = time.GetUtcNow();
        finding.Log(log.Outcome, target.Id, userId, now);
        Record(userId, release, finding, target, foundIn, log.Outcome, now);
        await db.SaveChangesAsync(cancellationToken);
        var view = await reader.ReadAsync(finding, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.FindingsAre(TrackerTelemetry.LoggedEvent, log.Outcome.ToString().ToLowerInvariant());
        LogLogged(finding.Id, log.Outcome, target.Id, release.Id, project.Id);
        return new FindingAnswer.Read(view);
    }

    /// <summary>The audit line of the release, and the history of the found-in issue and the logged one.</summary>
    private void Record(
        Guid userId,
        ReleaseRow release,
        ReleaseFindingRow finding,
        IssueRow logged,
        IssueRow? foundIn,
        FindingOutcome outcome,
        DateTimeOffset now)
    {
        var changes = new JsonObject
        {
            ["findingId"] = finding.Id,
            ["number"] = finding.Number,
            ["outcome"] = outcome.ToString(),
            ["key"] = logged.IssueKey,
        };
        audit.Record(release.ProjectId, userId, "release.finding_logged", "release", release.Id, changes, now);
        foreach (var issueId in new[] { foundIn?.Id, logged.Id }.OfType<Guid>().Distinct())
        {
            audit.Record(
                release.ProjectId, userId, "issue.finding_logged", "issue", issueId, (JsonObject)changes.DeepClone(), now);
        }
    }

    /// <summary>
    /// A new issue of the project's bug type from the report, under the found-in issue's epic. The stack and the area are the
    /// person's, absent is none; nobody is assigned, no release is named and it is not marked must-test.
    /// </summary>
    private async Task<(FindingAnswer? Refused, IssueRow? Issue)> CreateBugAsync(
        Guid userId,
        ProjectEntity project,
        ReleaseRow release,
        ReleaseFindingRow finding,
        IssueRow? foundIn,
        IReadOnlyList<AttachmentRow> files,
        FindingLogging log,
        CancellationToken cancellationToken)
    {
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var type = catalogue.TypeRow(catalogue.Types.Values.Single(each => each.IsDefect).Id)
            ?? throw new InvalidOperationException($"Project {project.Id} has no bug type.");
        var epic = await EpicOfAsync(foundIn, catalogue, cancellationToken);
        var request = new IssueBody(
            project.Id, type.Id, log.Title ?? finding.Title,
            await ReportAsync(release, finding, foundIn, files, cancellationToken), epic?.IssueKey, null,
            log.Priority ?? Enum.Parse<Priority>(finding.Severity), null, null, null, null, log.StackId, null, null, null,
            null, AreaId: log.AreaId);
        var edit = ((IssueEdit.Outcome.Valid)IssueEdit.ValidateCreate(request, type, catalogue.TypeRow(epic?.TypeId), ids))
            .Edit;
        var vocabulary = SortingVocabulary.Of(await classification.VocabularyAsync(project.Id, cancellationToken));
        if (SortingWrite.OfCreate(request).Errors(vocabulary) is { } unknown)
        {
            return (new FindingAnswer.Invalid(unknown), null);
        }

        var start = IssueWriteService.StartOf(catalogue, type, null, project.Id)
            ?? throw new InvalidOperationException($"Project {project.Id} has no status for a new bug.");
        var inserted = await issues.InsertAsync(
            project, userId, new NewIssue(request, edit, type, start.Id, epic?.Id, null), cancellationToken);
        switch (inserted.Refusal)
        {
            case IssueWrite.Invalid invalid:
                return (new FindingAnswer.Invalid(invalid.Errors), null);
            case IssueWrite.Refused refused:
                return (new FindingAnswer.Invalid(FieldErrors.One("stackId", refused.Detail)), null);
            case { } other:
                throw new InvalidOperationException($"A new bug was refused with {other.Name}.");
            default:
                await afterCommit.RunAsync(
                    db,
                    _ =>
                    {
                        IssueWriteService.CountCreated(type.Level, inserted.SortRequested);
                        return Task.CompletedTask;
                    },
                    cancellationToken);
                return (null, inserted.Row);
        }
    }

    /// <summary>A failed verdict on the found-in bug, recorded as any other, naming the finding.</summary>
    private async Task<(FindingAnswer? Refused, IssueRow? Issue)> ReturnAsync(
        Guid userId,
        ProjectEntity project,
        ReleaseRow release,
        ReleaseFindingRow finding,
        IssueRow? foundIn,
        FindingLogging log,
        CancellationToken cancellationToken)
    {
        var returnable = await reader.IsReturnableAsync(release, foundIn, cancellationToken);
        if (FindingRules.ReturnRefusal(Enum.Parse<ReleaseStatus>(release.Status), release.Version, returnable)
            is { } refused)
        {
            return (refused, null);
        }

        var bug = foundIn ?? throw new InvalidOperationException($"Finding {finding.Id} is returnable and found nowhere.");
        var verdict = new RecordedVerdict(
            TestVerdictResult.FAIL, log.Checked, FindingRules.ReturnNote(finding.Number, finding.Title, finding.Actual));
        var outcome = await verdicts.RecordByFindingAsync(
            userId, project, release, bug, verdict, log.Replaces, finding.Id, finding.RunId, cancellationToken);
        return outcome switch
        {
            TestVerdictOutcome.Recorded => (null, bug),
            TestVerdictOutcome.CheckChanged => (new FindingAnswer.CheckChanged(), null),
            TestVerdictOutcome.Stale => (new FindingAnswer.IssueStale(), null),
            TestVerdictOutcome.Frozen frozen => (new FindingAnswer.Frozen(frozen.Detail), null),
            TestVerdictOutcome.NotAReleaseIssue or TestVerdictOutcome.NotFound => (new FindingAnswer.NotReturnable(), null),
            _ => throw new InvalidOperationException($"A returned finding's verdict answered {outcome.Name}."),
        };
    }

    /// <summary>A comment with the report on an open issue of the project that already describes it.</summary>
    private async Task<(FindingAnswer? Refused, IssueRow? Issue)> AddToAsync(
        Guid userId,
        ProjectEntity project,
        ReleaseRow release,
        ReleaseFindingRow finding,
        IssueRow? foundIn,
        IReadOnlyList<AttachmentRow> files,
        FindingLogging log,
        CancellationToken cancellationToken)
    {
        var named = await db.LiveIssues()
            .SingleOrDefaultAsync(
                issue => issue.IssueKey == log.IssueKey && issue.ProjectId == project.Id, cancellationToken);
        if (named is null)
        {
            return (new FindingAnswer.NotFound(), null);
        }

        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        if (FindingRules.ExistingRefusal(
                IssueCatalogue.LevelOf(catalogue.Types[named.TypeId]),
                IssueCatalogue.KindOf(catalogue.Statuses[named.StatusId])) is { } refused)
        {
            return (refused, null);
        }

        var report = await ReportAsync(release, finding, foundIn, files, cancellationToken);
        var comment = FindingRules.SeenAgainComment(
            finding.Number, await findings.StackNameAsync(release, cancellationToken), release.Version, report);
        await comments.StageAsync(userId, project.Id, named, comment, time.GetUtcNow(), cancellationToken);
        return (null, named);
    }

    private async Task<string> ReportAsync(
        ReleaseRow release,
        ReleaseFindingRow finding,
        IssueRow? foundIn,
        IReadOnlyList<AttachmentRow> files,
        CancellationToken cancellationToken) =>
        BugReportText.Of(
            finding, foundIn?.IssueKey, await findings.StackNameAsync(release, cancellationToken), release.Version,
            files.Select(file => (file.Id, file.Filename, file.ContentType)).ToList());

    /// <summary>The epic above the issue: a story's parent, or a task's story's parent. Null when it has none.</summary>
    private async Task<IssueRow?> EpicOfAsync(IssueRow? issue, IssueCatalogue catalogue, CancellationToken cancellationToken)
    {
        var above = issue?.ParentId;
        while (above is { } parentId
            && await db.LiveIssues().AsNoTracking().SingleOrDefaultAsync(row => row.Id == parentId, cancellationToken)
                is { } parent)
        {
            if (IssueCatalogue.LevelOf(catalogue.Types[parent.TypeId]) == IssueLevel.EPIC)
            {
                return parent;
            }

            above = parent.ParentId;
        }

        return null;
    }

    private async Task<FindingAnswer> ShutAsync(
        Guid userId, ReleaseRow release, Guid findingId, FindingClosing closing, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (closing.DuplicateOfId is { } other)
        {
            await LockBothAsync(findingId, other, cancellationToken);
        }

        if (await findings.LockedAsync(release.Id, findingId, cancellationToken) is not { } finding)
        {
            return new FindingAnswer.NotFound();
        }

        if (FindingRules.OpenRefusal(finding.Status, finding.RowVersion, closing.RowVersion) is { } refused)
        {
            return refused;
        }

        if (closing.DuplicateOfId is { } targetId)
        {
            var target = await db.Set<ReleaseFindingRow>().AsNoTracking()
                .SingleOrDefaultAsync(
                    row => row.Id == targetId && row.ProjectId == finding.ProjectId, cancellationToken);
            if (!FindingRules.IsDuplicateTarget(finding.Id, target))
            {
                return new FindingAnswer.NotADuplicateTarget();
            }
        }

        var now = time.GetUtcNow();
        finding.Close(closing.Reason, closing.Note, closing.DuplicateOfId, userId, now);
        if (FindingRules.IsNotABugRuling(finding.Kind, closing.Reason))
        {
            await TellNotABugAsync(userId, release, finding, now, cancellationToken);
        }

        audit.Record(
            release.ProjectId, userId, "release.finding_closed", "release", release.Id,
            new JsonObject
            {
                ["findingId"] = finding.Id,
                ["number"] = finding.Number,
                ["reason"] = closing.Reason.ToString(),
            },
            now);
        await db.SaveChangesAsync(cancellationToken);
        var view = await reader.ReadAsync(finding, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.FindingsAre(TrackerTelemetry.ClosedEvent, closing.Reason.ToString().ToLowerInvariant());
        LogClosed(finding.Id, closing.Reason, userId);
        return new FindingAnswer.Read(view);
    }

    /// <summary>
    /// Both rows of a duplicate, locked in id order: of two findings closed as each other's at once, the second reads the
    /// first as a duplicate and is refused, and neither waits on the other.
    /// </summary>
    private Task LockBothAsync(Guid findingId, Guid otherId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT id FROM release_finding WHERE id = {findingId} OR id = {otherId} ORDER BY id FOR UPDATE",
            cancellationToken);

    private async Task TellNotABugAsync(
        Guid userId, ReleaseRow release, ReleaseFindingRow finding, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await db.LiveIssues().SingleOrDefaultAsync(issue => issue.Id == finding.FoundInIssueId, cancellationToken)
            is not { } foundIn)
        {
            return;
        }

        var comment = FindingRules.NotABugComment(
            finding.Number, await findings.StackNameAsync(release, cancellationToken), release.Version, finding.CloseNote);
        await comments.StageAsync(userId, release.ProjectId, foundIn, comment, now, cancellationToken);
    }

    private async Task<FindingAnswer> OpenAgainAsync(
        Guid userId, ReleaseRow release, Guid findingId, int rowVersion, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await findings.LockedAsync(release.Id, findingId, cancellationToken) is not { } finding)
        {
            return new FindingAnswer.NotFound();
        }

        var issueLive = await db.LiveIssues().AnyAsync(issue => issue.Id == finding.IssueId, cancellationToken);
        if (FindingRules.ReopenRefusal(finding.Status, finding.Outcome, issueLive, finding.RowVersion, rowVersion)
            is { } refused)
        {
            return refused;
        }

        var now = time.GetUtcNow();
        finding.Reopen(now);
        audit.Record(
            release.ProjectId, userId, "release.finding_reopened", "release", release.Id,
            new JsonObject { ["findingId"] = finding.Id, ["number"] = finding.Number }, now);
        await db.SaveChangesAsync(cancellationToken);
        var view = await reader.ReadAsync(finding, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.FindingsAre(TrackerTelemetry.ReopenedEvent);
        LogReopened(finding.Id, userId);
        return new FindingAnswer.Read(view);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Logged finding {FindingId} as {Outcome} to issue {IssueId} in release {ReleaseId} of project {ProjectId}")]
    private partial void LogLogged(Guid findingId, FindingOutcome outcome, Guid issueId, Guid releaseId, Guid projectId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Finding {FindingId} was not logged as {Outcome}: {Refusal}")]
    private partial void LogRefused(Guid findingId, FindingOutcome outcome, string refusal);

    [LoggerMessage(Level = LogLevel.Information, Message = "Finding {FindingId} closed as {Reason} by {UserId}")]
    private partial void LogClosed(Guid findingId, FindingCloseReason reason, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Finding {FindingId} reopened by {UserId}")]
    private partial void LogReopened(Guid findingId, Guid userId);
}
