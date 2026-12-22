using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using PullRequestRow = Tcms.Tracker.Persistence.IssuePullRequest;

namespace Tcms.Tracker.Sorting;

/// <summary>
/// Plan 040's queue: the batch a run is handed, the answers it sends back and "sort unsorted issues". Each runs in one
/// transaction that locks the issues it writes. No title or summary goes into a span or a metric.
/// </summary>
internal sealed class SortingService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectClassification classification,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string WriteIssue = "issue:write";
    private const string Contribute = "project:contribute";
    private const int MaxAreaName = 100;
    private const int MaxSummary = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<SortingReply<SortingBatch>> TakeAsync(Guid userId, Guid projectId, int? limit, CancellationToken cancellationToken) =>
        GatedAsync<SortingBatch>(TrackerTelemetry.SortingTakeSpan, userId, projectId, WriteIssue, async project =>
        {
            var most = limit ?? SortingBatches.MaxBatch;
            return most is < 1 or > SortingBatches.MaxBatch
                ? new SortingReply<SortingBatch>.Invalid(
                    FieldErrors.One("limit", $"Ask for 1 to {SortingBatches.MaxBatch} issues."))
                : new SortingReply<SortingBatch>.Ok(await HandOutAsync(project.Id, most, cancellationToken));
        }, cancellationToken);

    public Task<SortingReply<SortingOutcome>> ApplyAsync(
        Guid userId, Guid projectId, SortingAnswers body, CancellationToken cancellationToken) =>
        GatedAsync<SortingOutcome>(TrackerTelemetry.SortingApplySpan, userId, projectId, WriteIssue, async project =>
            Errors(body) is { } errors
                ? new SortingReply<SortingOutcome>.Invalid(errors)
                : new SortingReply<SortingOutcome>.Ok(await WriteAsync(userId, project, body.Results, cancellationToken)),
            cancellationToken);

    /// <summary>Queues every live issue missing a value a run may fill, and answers how many were not already waiting.</summary>
    public Task<SortingReply<SortingRequestResult>> RequestAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        GatedAsync<SortingRequestResult>(TrackerTelemetry.SortingRequestSpan, userId, projectId, Contribute, async project =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var candidates = await db.LiveIssues().Where(issue => issue.ProjectId == project.Id)
                .Select(issue => issue.Id)
                .ToListAsync(cancellationToken);
            await db.LockIssuesAsync(candidates, cancellationToken);
            var issues = await db.LiveIssues().Where(issue => issue.ProjectId == project.Id).ToListAsync(cancellationToken);
            var vocabulary = await VocabularyAsync(project.Id, cancellationToken);
            var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
            var releases = await db.ReleaseSlotsAsync(issues, cancellationToken);
            var now = time.GetUtcNow();
            var queued = 0;
            foreach (var issue in issues)
            {
                var release = releases.SlotOf(issue);
                var missing = SortingRules.IsMissingAValue(
                    SortingState.Of(issue), vocabulary, IsEpic(catalogue, issue), IssueReleaseRules.IsFrozen(release));
                var waiting = SortRequest.IsWaiting(issue);
                if (missing && SortRequest.Mark(issue, release, now) && !waiting)
                {
                    queued++;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            SortRequest.Count(queued);
            return new SortingReply<SortingRequestResult>.Ok(new SortingRequestResult(queued));
        }, cancellationToken);

    /// <summary>
    /// Longest waiting first. An issue with nothing to fill, a frozen one included, stops waiting and the next takes its place.
    /// The attempt is counted in the transaction the issue is read in.
    /// </summary>
    private async Task<SortingBatch> HandOutAsync(Guid projectId, int most, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var vocabulary = await VocabularyAsync(projectId, cancellationToken);
        var catalogue = await IssueCatalogue.LoadAsync(db, [projectId], cancellationToken);
        var stacks = await db.ActiveStackNamesAsync(projectId, cancellationToken);
        var handed = new List<(IssueRow Issue, IReadOnlyList<SortingField> Fillable)>();
        var handedIds = new List<Guid>();
        while (handed.Count < most)
        {
            var next = await Waiting(projectId).Where(issue => !handedIds.Contains(issue.Id))
                .OrderBy(issue => issue.SortRequestedAt).ThenBy(issue => issue.KeySeq)
                .Take(most - handed.Count)
                .Select(issue => issue.Id)
                .ToListAsync(cancellationToken);
            if (next.Count == 0)
            {
                break;
            }

            await db.LockIssuesAsync(next, cancellationToken);
            var rows = await Waiting(projectId).Where(issue => next.Contains(issue.Id))
                .OrderBy(issue => issue.SortRequestedAt).ThenBy(issue => issue.KeySeq)
                .ToListAsync(cancellationToken);
            var releases = await db.ReleaseSlotsAsync(rows, cancellationToken);
            foreach (var issue in rows)
            {
                var fillable = SortingRules.Fillable(
                    SortingState.Of(issue), vocabulary, IsEpic(catalogue, issue), IssueReleaseRules.IsFrozen(releases.SlotOf(issue)));
                if (fillable.Count == 0)
                {
                    issue.StopWaitingForSorting();
                    continue;
                }

                issue.CountSortAttempt();
                handed.Add((issue, fillable));
                handedIds.Add(issue.Id);
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        var remaining = await Waiting(projectId).CountAsync(issue => !handedIds.Contains(issue.Id), cancellationToken);
        var batch = new SortingBatch(
            areas: [.. vocabulary.Areas.Values],
            audiences: [.. vocabulary.Audiences.Values],
            issues: await BatchIssuesAsync(handed, catalogue, vocabulary, stacks, cancellationToken),
            proposedAreas: await ProposedNamesAsync(projectId, cancellationToken),
            remaining: remaining,
            stacks: [.. stacks.Values]);
        await transaction.CommitAsync(cancellationToken);
        return batch;
    }

    private IQueryable<IssueRow> Waiting(Guid projectId) => db.LiveIssues().Where(issue =>
        issue.ProjectId == projectId && issue.SortRequestedAt != null && issue.SortAttempts < SortRequest.MaxAttempts);

    private async Task<IReadOnlyList<SortingBatchIssue>> BatchIssuesAsync(
        IReadOnlyList<(IssueRow Issue, IReadOnlyList<SortingField> Fillable)> handed,
        IssueCatalogue catalogue,
        SortingVocabulary vocabulary,
        IReadOnlyDictionary<Guid, string> stacks,
        CancellationToken cancellationToken)
    {
        var issueIds = handed.Select(entry => entry.Issue.Id).ToList();
        var parentIds = handed.Select(entry => entry.Issue.ParentId).OfType<Guid>().Distinct().ToList();
        var parents = await db.LiveIssues().AsNoTracking()
            .Where(issue => parentIds.Contains(issue.Id))
            .ToDictionaryAsync(issue => issue.Id, issue => issue.Title, cancellationToken);
        var pullRequests = (await db.Set<PullRequestRow>().AsNoTracking()
                .Where(row => issueIds.Contains(row.IssueId) && row.Delivers)
                .OrderBy(row => row.Number)
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.IssueId, row => row.Title);
        return
        [
            .. handed.Select(entry => SortingBatches.Issue(
                entry.Issue,
                catalogue.Types[entry.Issue.TypeId].Name,
                entry.Issue.ParentId is { } parent ? parents.GetValueOrDefault(parent) : null,
                [.. pullRequests[entry.Issue.Id]],
                entry.Fillable,
                vocabulary,
                stacks)),
        ];
    }

    private async Task<IReadOnlyList<string>> ProposedNamesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var names = await db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ProjectId == projectId && issue.ProposedArea != null)
            .OrderBy(issue => issue.KeySeq)
            .Select(issue => issue.ProposedArea!)
            .ToListAsync(cancellationToken);
        return [.. names.Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private async Task<SortingOutcome> WriteAsync(
        Guid userId, ProjectEntity project, IReadOnlyList<SortingAnswer> answers, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var keys = answers.Select(answer => answer.Key).Distinct().ToList();
        var named = db.LiveIssues().Where(issue => issue.ProjectId == project.Id && keys.Contains(issue.IssueKey));
        await db.LockIssuesAsync(await named.Select(issue => issue.Id).ToListAsync(cancellationToken), cancellationToken);
        var issues = await named.ToDictionaryAsync(issue => issue.IssueKey, cancellationToken);
        var vocabulary = await VocabularyAsync(project.Id, cancellationToken);
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var releases = await db.ReleaseSlotsAsync(issues.Values, cancellationToken);
        var stacks = await LockedStacksAsync(project.Id, answers, cancellationToken);
        var now = time.GetUtcNow();
        var results = new List<SortingResult>();
        var placements = new List<(IssuePlacement Before, IssuePlacement After)>();
        foreach (var answer in answers)
        {
            if (!issues.TryGetValue(answer.Key, out var issue))
            {
                results.Add(Skipped(answer.Key, SortingSkipReason.NotFound));
                continue;
            }

            if (IssueReleaseRules.IsFrozen(releases.SlotOf(issue)))
            {
                issue.StopWaitingForSorting();
                results.Add(Skipped(answer.Key, SortingSkipReason.Frozen));
                continue;
            }

            var answered = string.IsNullOrEmpty(answer.Revision) || answer.Revision == SortingBatches.Revision(issue);
            var marked = SortingState.Of(issue);
            var before = IssuePlacement.Of(issue);
            var decision = SortingRules.Decide(answer, marked, vocabulary, stacks, IsEpic(catalogue, issue));
            if (decision.WritesAnything)
            {
                issue.Sort(decision, userId, now);
                if (decision.StackId is { } stackId)
                {
                    var after = before with { StackId = stackId };
                    issue.Place(after, userId, now);
                    placements.Add((before, after));
                    foreach (var (action, changes) in PlacementHistory.Entries(
                                 issue.IssueKey, before, after, new StackFacts(stackId, stacks[stackId], false, null)))
                    {
                        Audit(project, userId, issue, action, changes, now);
                    }
                }

                Audit(project, userId, issue, "issue.sorted", History(issue, marked, decision, vocabulary), now);
            }

            if (answered)
            {
                issue.StopWaitingForSorting();
            }

            results.Add(new SortingResult(answer.Key, decision.ProposedArea, decision.Set, decision.Skipped));
        }

        if (results.Any(result => result.Set.Count > 0 || result.ProposedArea is not null))
        {
            await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        placements.ForEach(moved => PlacementHistory.Count(moved.Before, moved.After));
        Count(results);
        return new SortingOutcome(results);
    }

    /// <summary>The named stacks are share-locked before they are read, so one cannot be archived under the write.</summary>
    private async Task<IReadOnlyDictionary<Guid, string>> LockedStacksAsync(
        Guid projectId, IReadOnlyList<SortingAnswer> answers, CancellationToken cancellationToken)
    {
        var stacks = await db.ActiveStackNamesAsync(projectId, cancellationToken);
        var wanted = answers.Where(answer => !string.IsNullOrWhiteSpace(answer.Stack))
            .Select(answer => SortingRules.IdOf(stacks, answer.Stack!.Trim()))
            .OfType<Guid>().Distinct().Order().ToList();
        if (wanted.Count == 0)
        {
            return stacks;
        }

        foreach (var stackId in wanted)
        {
            await db.ShareStackAsync(stackId, cancellationToken);
        }

        return await db.ActiveStackNamesAsync(projectId, cancellationToken);
    }

    private static JsonObject History(IssueRow issue, SortingState before, SortingDecision decision, SortingVocabulary vocabulary)
    {
        var changes = new JsonObject { ["key"] = issue.IssueKey };
        SortingMarks.Record(changes, before, SortingState.Of(issue), vocabulary);
        if (decision.ProposedArea is { } proposed)
        {
            changes["proposedArea"] = proposed;
        }

        return changes;
    }

    private static SortingResult Skipped(string key, SortingSkipReason reason) =>
        new(key, null, [], [new SortingSkip(null, reason)]);

    private static void Count(IReadOnlyList<SortingResult> results)
    {
        foreach (var result in results)
        {
            foreach (var field in result.Set)
            {
                CountField(field, "set");
            }

            if (result.ProposedArea is not null)
            {
                CountField(SortingField.AREA, "proposed");
            }

            foreach (var skip in result.Skipped)
            {
                CountField(skip.Field, OutcomeOf(skip.Reason));
            }
        }
    }

    private static string OutcomeOf(SortingSkipReason reason) => reason switch
    {
        SortingSkipReason.Confirmed => "confirmed",
        SortingSkipReason.AlreadySet => "already-set",
        SortingSkipReason.Frozen => "frozen",
        SortingSkipReason.UnknownValue => "unknown-value",
        SortingSkipReason.Epic => "epic",
        _ => "not-found",
    };

    private static void CountField(SortingField? field, string outcome) =>
        TrackerTelemetry.SortingFields.Add(
            1,
            new KeyValuePair<string, object?>(TrackerTelemetry.FieldTag, field?.ToString().ToLowerInvariant() ?? "issue"),
            new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));

    private static IReadOnlyDictionary<string, IReadOnlyList<string>>? Errors(SortingAnswers body)
    {
        if (body.Results is not { Count: >= 1 and <= SortingBatches.MaxBatch } results
            || results.Any(answer => string.IsNullOrWhiteSpace(answer?.Key)))
        {
            return FieldErrors.One("results", $"Send 1 to {SortingBatches.MaxBatch} results, each naming an issue's key.");
        }

        if (results.Any(answer => answer.Area?.Trim().Length > MaxAreaName))
        {
            return FieldErrors.One("results", $"An area name is at most {MaxAreaName} characters.");
        }

        return results.Any(answer => answer.Summary?.Trim() is { } summary
                && (summary.Length > MaxSummary || summary.ReplaceLineEndings(string.Empty) != summary))
            ? FieldErrors.One("results", $"A summary is one line of at most {MaxSummary} characters.")
            : null;
    }

    private async Task<SortingVocabulary> VocabularyAsync(Guid projectId, CancellationToken cancellationToken) =>
        SortingVocabulary.Of(await classification.VocabularyAsync(projectId, cancellationToken));

    private static bool IsEpic(IssueCatalogue catalogue, IssueRow issue) =>
        IssueCatalogue.LevelOf(catalogue.Types[issue.TypeId]) == IssueLevel.EPIC;

    private void Audit(ProjectEntity project, Guid userId, IssueRow issue, string action, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, project.Id, userId, token.Token?.TokenId, action, "issue", [issue.Id], changes.ToJsonString(), now));

    private async Task<SortingReply<T>> GatedAsync<T>(
        string span,
        Guid userId,
        Guid projectId,
        string permission,
        Func<ProjectEntity, Task<SortingReply<T>>> work,
        CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        try
        {
            var reply = await scope.GateAsync(userId, projectId, permission, cancellationToken) switch
            {
                TrackerGate<ProjectEntity>.Allowed allowed => await work(allowed.Value),
                TrackerGate<ProjectEntity>.Denied => new SortingReply<T>.Forbidden(),
                _ => new SortingReply<T>.NotFound(),
            };
            activity?.SetTag(TelemetryAttributes.Outcome, reply.GetType().Name);
            return reply;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }
}
