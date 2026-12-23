using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Packs;
using Tcms.Tracker.Sorting;
using Tcms.Tracker.Workflow;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueTransitionRow = Tcms.Tracker.Persistence.IssueTransition;
using LinkRow = Tcms.Tracker.Persistence.IssuePullRequest;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.PullRequests;

/// <summary>
/// Applies <c>integration.pull_request_changed</c> to the issues the pull request names (plan 038 §2): stores or removes the link,
/// then lets the change of the link, never the delivery alone, move the card, hold a merge or finish the issue. Delivery is at least
/// once: the stored link says what is already applied, so a repeat changes nothing, and an event older than the link's is ignored.
/// The project's membership locks are taken first (plan 041 §2: a move here may join or leave an open release, and a cut locks
/// that release before its issues); then the issues named are row-locked in id order, so two deliveries of one pull request cannot
/// both read the same sibling states. Between the two, the cut releases those issues are in are locked, since a move here may be a
/// failed issue's fix (plan 044) and a release is locked before its issues.
/// </summary>
internal sealed partial class PullRequestHandler(
    TcmsDbContext db,
    TransitionService transitions,
    PackWriteRequests packs,
    TrackerAudit audit,
    IOutbox outbox,
    ICompanyContext companyContext,
    IProjectRepositories repositories,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<PullRequestHandler> logger) : IOutboxHandler<PullRequestChanged>
{
    private const string ToReview = "to_review";
    private const string ToWorking = "to_working";
    private const string Completed = "completed";
    private const string Included = "included";
    private const string Held = "held";
    private const string Waiting = "waiting";
    private const string Refused = "refused";
    private const string Stale = "stale";
    private const string Unmoved = "unmoved";

    public async Task HandleAsync(OutboxMessage message, PullRequestChanged change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.PullRequestSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, change.ProjectId);
        try
        {
            var outcomes = new List<string>();
            var queued = new List<Guid>();
            await using (var transaction = await WriteTransaction.BeginAsync(db, cancellationToken))
            {
                await ApplyAsync(change, outcomes, queued, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            SortRequest.Count(queued.Count);
            foreach (var outcome in outcomes)
            {
                TrackerTelemetry.PullRequestMoves.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
            }
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task ApplyAsync(
        PullRequestChanged change, List<string> outcomes, List<Guid> queued, CancellationToken cancellationToken)
    {
        var project = await db.Set<ProjectEntity>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == change.ProjectId, cancellationToken);
        if (project is null)
        {
            LogProjectGone(change.ProjectId);
            return;
        }

        var named = change.References.DistinctBy(reference => reference.IssueKey).ToDictionary(reference => reference.IssueKey, StringComparer.Ordinal);
        var keys = named.Keys.ToList();
        var namedIds = await db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ProjectId == project.Id && keys.Contains(issue.IssueKey))
            .Select(issue => issue.Id)
            .ToListAsync(cancellationToken);
        var linkedIds = await db.Set<LinkRow>().AsNoTracking()
            .Where(link => link.ProjectId == project.Id && link.Url == change.Url)
            .Select(link => link.IssueId)
            .ToListAsync(cancellationToken);
        var involved = namedIds.Union(linkedIds).Order().ToArray();
        if (involved.Length == 0)
        {
            return;
        }

        await db.HoldMembershipAsync(await db.ActiveStackIdsAsync(project.Id, cancellationToken), cancellationToken);
        await packs.HoldCutReleasesAsync(involved, cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM issue WHERE id = ANY({involved}) ORDER BY id FOR UPDATE", cancellationToken);
        var issues = await db.LiveIssues()
            .Where(issue => involved.Contains(issue.Id))
            .OrderBy(issue => issue.KeySeq).ThenBy(issue => issue.Id)
            .ToListAsync(cancellationToken);
        var links = (await db.Set<LinkRow>().Where(link => involved.Contains(link.IssueId)).ToListAsync(cancellationToken))
            .ToLookup(link => link.IssueId);
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        foreach (var issue in issues)
        {
            var scene = new Scene(project, change, issue, links[issue.Id].ToList(), catalogue, time.GetUtcNow());
            await ApplyToIssueAsync(scene, named.GetValueOrDefault(issue.IssueKey), outcomes, queued, cancellationToken);
        }
    }

    private async Task ApplyToIssueAsync(
        Scene scene, NamedIssue? reference, List<string> outcomes, List<Guid> queued, CancellationToken cancellationToken)
    {
        var (_, change, issue, all, _, now) = scene;
        var link = all.SingleOrDefault(row => row.Url == change.Url);
        if (link is not null && link.GithubUpdatedAt >= change.UpdatedAt.UtcDateTime)
        {
            LogRepeatedOrOlderEvent(issue.Id);
            outcomes.Add(Stale);
            return;
        }

        var before = link is null ? null : new LinkSeen(Enum.Parse<PullRequestState>(link.State), link.Delivers);
        LinkSeen? after = null;
        if (reference is not null)
        {
            after = new LinkSeen(change.State, reference.Delivers);
            link = link is null ? Link(scene, reference.Delivers) : Update(scene, link, reference.Delivers, before != after);
        }
        else if (link is not null && before!.State != PullRequestState.MERGED)
        {
            db.Remove(link);
            RecordLink(scene, "issue.pull_request_unlinked", link, null);
        }
        else
        {
            return;
        }

        var step = PullRequestRules.StepOf(before, after, change.FromFork);
        if (step == LinkStep.Merged
            && SortRequest.Mark(issue, await db.ReleaseSlotAsync(issue.ReleaseId, cancellationToken), now, outbox))
        {
            queued.Add(issue.Id);
        }

        if (step == LinkStep.None || IsEpic(scene))
        {
            return;
        }

        var others = all.Where(row => row != link).Select(row => new Sibling(Enum.Parse<PullRequestState>(row.State), row.Delivers, row.FromFork, row.MergeHeld)).ToList();
        var status = scene.Catalogue.Statuses[issue.StatusId];
        var effect = PullRequestRules.Effect(
            step, change.IntoDefaultBranch, others, new IssueStanding(IssueCatalogue.RoleOf(status), IssueCatalogue.KindOf(status)));
        if (effect.ClearsMark)
        {
            issue.ClearMergeWaiting(now);
        }

        switch (effect.Kind)
        {
            case EffectKind.ToReview:
                outcomes.Add(await MoveAsync(scene, IssueStatusRole.IN_REVIEW, ToReview, cancellationToken));
                break;
            case EffectKind.ToWorking:
                outcomes.Add(await MoveAsync(scene, IssueStatusRole.WORKING, ToWorking, cancellationToken));
                break;
            case EffectKind.Hold:
                link!.Hold(now);
                outcomes.Add(Held);
                break;
            case EffectKind.Complete:
                outcomes.Add(await CompleteAsync(scene, cancellationToken));
                break;
            default:
                outcomes.Add(Unmoved);
                break;
        }
    }

    private LinkRow Link(Scene scene, bool delivers)
    {
        var (project, change, issue, all, _, now) = scene;
        var link = LinkRow.Linked(
            ids.NewId(), CompanyId, project.Id, issue.Id, change.Url, change.Repository, change.Number, change.Title, change.BaseBranch,
            change.AuthorLogin, change.State, delivers, change.IntoDefaultBranch, change.FromFork, change.UpdatedAt, now);
        db.Add(link);
        all.Add(link);
        RecordLink(scene, "issue.pull_request_linked", link, null);
        return link;
    }

    private LinkRow Update(Scene scene, LinkRow link, bool delivers, bool changed)
    {
        var change = scene.Change;
        var previous = link.State;
        link.Record(
            change.Title, change.BaseBranch, change.AuthorLogin, change.State, delivers, change.IntoDefaultBranch, change.FromFork,
            change.UpdatedAt, scene.Now);
        if (changed)
        {
            RecordLink(scene, "issue.pull_request_changed", link, previous);
        }

        return link;
    }

    private void RecordLink(Scene scene, string action, LinkRow link, string? previousState) =>
        audit.Record(
            scene.Project.Id, null, action, "issue_pull_request", link.Id,
            new JsonObject
            {
                ["key"] = scene.Issue.IssueKey,
                ["repository"] = link.RepositoryName,
                ["number"] = link.Number,
                ["state"] = link.State,
                ["previousState"] = previousState,
                ["delivers"] = link.Delivers,
            },
            scene.Now);

    private async Task<string> MoveAsync(Scene scene, IssueStatusRole role, string outcome, CancellationToken cancellationToken)
    {
        var target = scene.Catalogue.StatusIn(role);
        if (target is null)
        {
            return Unmoved;
        }

        switch (await transitions.MoveByAutomationAsync(scene.Project, scene.Issue, target.Id, cancellationToken))
        {
            case AutomatedMove.Moved:
                return outcome;
            case AutomatedMove.NotAllowed:
                LogRefused(scene.Issue.Id);
                audit.Record(
                    scene.Project.Id, null, "issue.move_refused", "issue", scene.Issue.Id,
                    new JsonObject { ["key"] = scene.Issue.IssueKey, ["to"] = target.Name, ["reason"] = "the workflow lists no such move" },
                    scene.Now);
                return Refused;
            case AutomatedMove.Stale:
                throw new InvalidOperationException($"Another write landed on issue {scene.Issue.Id}; the delivery is retried.");
            default:
                return Unmoved;
        }
    }

    /// <summary>Plan 038 §2's <b>Complete</b>: the rules decide, this reads their facts and carries the decision out.</summary>
    private async Task<string> CompleteAsync(Scene scene, CancellationToken cancellationToken)
    {
        var (project, change, issue, all, catalogue, now) = scene;
        foreach (var held in all.Where(row => row.MergeHeld))
        {
            held.ReleaseHold(now);
        }

        var status = catalogue.Statuses[issue.StatusId];
        var done = catalogue.StatusIn(IssueStatusRole.DONE);
        var release = await db.ReleaseSlotAsync(issue.ReleaseId, cancellationToken);
        var repository = (await repositories.ForProjectAsync(project.Id, cancellationToken)).FirstOrDefault(row => row.Id == change.RepositoryId);
        var facts = new CompleteFacts(
            IssueCatalogue.RoleOf(status),
            IssueCatalogue.KindOf(status),
            issue.ReleaseId is not null && issue.ReleaseIncludedAt is not null,
            release?.Status,
            issue.StackId,
            repository?.StackId,
            await db.ActiveStackIdsAsync(project.Id, cancellationToken),
            done is not null && await db.Set<IssueTransitionRow>()
                .AnyAsync(move => move.FromStatusId == issue.StatusId && move.ToStatusId == done.Id, cancellationToken),
            PullRequestRules.NeedsSecondPerson(await db.ReviewSettingsAsync(project.Id, cancellationToken), issue.AssigneeId is not null));
        var decision = PullRequestRules.Complete(facts);
        if (decision.SetStack is { } stackId)
        {
            await SetStackAsync(scene, stackId, decision.Action != CompleteAction.MoveToDone, cancellationToken);
        }

        switch (decision.Action)
        {
            case CompleteAction.Wait:
                return WaitFor(scene, decision.Reason!.Value);
            case CompleteAction.MoveToDone:
                var moved = await transitions.MoveByAutomationAsync(project, issue, done!.Id, cancellationToken);
                return moved switch
                {
                    AutomatedMove.Moved => Completed,
                    AutomatedMove.Stale => throw new InvalidOperationException($"Another write landed on issue {issue.Id}; the delivery is retried."),
                    _ => WaitFor(scene, MergeWaitingReason.MOVE_NOT_ALLOWED),
                };
            case CompleteAction.IncludeInRelease:
                return await IncludeAsync(scene, release, cancellationToken);
            default:
                return Unmoved;
        }
    }

    /// <param name="record">False when the move that follows carries the stack in its own history row.</param>
    private async Task SetStackAsync(Scene scene, Guid stackId, bool record, CancellationToken cancellationToken)
    {
        var issue = scene.Issue;
        var before = IssuePlacement.Of(issue);
        var after = before with { StackId = stackId };
        var stack = await db.StackFactsAsync(scene.Project.Id, stackId, holding: true, cancellationToken);
        issue.Place(after, null, scene.Now);
        if (record)
        {
            RecordPlacement(scene, before, after, stack);
        }

        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
    }

    private async Task<string> IncludeAsync(Scene scene, ReleaseSlot? release, CancellationToken cancellationToken)
    {
        var issue = scene.Issue;
        var before = IssuePlacement.Of(issue);
        var stack = before.StackId is { } stackId && before.ReleaseId is null
            ? await db.StackFactsAsync(scene.Project.Id, stackId, holding: true, cancellationToken)
            : null;
        if (IssueReleaseRules.Include(isEpic: false, before, release, stack) is not PlacementDecision.Placed placed || placed.Next == before)
        {
            return Unmoved;
        }

        issue.Place(placed.Next, null, scene.Now);
        RecordPlacement(scene, before, placed.Next, stack);
        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        PlacementHistory.Count(before, placed.Next);
        return Included;
    }

    private string WaitFor(Scene scene, MergeWaitingReason reason)
    {
        if (scene.Issue.WaitForMerge(reason, scene.Now))
        {
            audit.Record(
                scene.Project.Id, null, "issue.merge_waiting", "issue", scene.Issue.Id,
                new JsonObject { ["key"] = scene.Issue.IssueKey, ["reason"] = reason.ToString() }, scene.Now);
        }

        return Waiting;
    }

    private void RecordPlacement(Scene scene, IssuePlacement before, IssuePlacement after, StackFacts? stack)
    {
        foreach (var (action, changes) in PlacementHistory.Entries(scene.Issue.IssueKey, before, after, stack))
        {
            audit.Record(scene.Project.Id, null, action, "issue", scene.Issue.Id, changes, scene.Now);
        }
    }

    private bool IsEpic(Scene scene) =>
        IssueCatalogue.LevelOf(scene.Catalogue.Types[scene.Issue.TypeId]) == IssueLevel.EPIC;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    [LoggerMessage(Level = LogLevel.Warning, Message = "A pull request change names project {ProjectId}, which no longer exists; nothing was applied.")]
    private partial void LogProjectGone(Guid projectId);

    [LoggerMessage(Level = LogLevel.Information, Message = "A pull request event no newer than the stored link was ignored for issue {IssueId}.")]
    private partial void LogRepeatedOrOlderEvent(Guid issueId);

    [LoggerMessage(Level = LogLevel.Information, Message = "The workflow forbids the move a pull request asked of issue {IssueId}; the card stays.")]
    private partial void LogRefused(Guid issueId);

    /// <summary>One issue named by one change, with everything its rules read.</summary>
    private sealed record Scene(
        ProjectEntity Project,
        PullRequestChanged Change,
        IssueRow Issue,
        List<LinkRow> Links,
        IssueCatalogue Catalogue,
        DateTimeOffset Now);
}
