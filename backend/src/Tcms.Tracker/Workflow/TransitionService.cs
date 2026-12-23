using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Packs;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTransitionRow = Tcms.Tracker.Persistence.IssueTransition;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Workflow;

/// <summary>
/// The Java <c>TransitionService</c>: the only path <c>issue.status_id</c> is moved on, so the workflow's legal moves are one rule
/// in one place. A move costs <c>issue:write</c>; there is no separate board key.
/// </summary>
internal sealed class TransitionService(
    TcmsDbContext db,
    ProjectScope scope,
    IssueViews views,
    TrackerAudit audit,
    IOutbox outbox,
    AfterCommit afterCommit,
    PackWriteRequests packs,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time) : ITransitionService
{
    private const string WriteIssue = "issue:write";

    /// <summary>
    /// Another write landed on the issue between the read and the save. Two people moving one card at once is not a conflict to
    /// report: the loser reads the issue again and moves it from where it now is, so the last write wins and a move to where the
    /// card already is answers as the retry it is.
    /// </summary>
    private const int StaleRetries = 2;

    private const string CloseRefusedDetail =
        "Closing an issue you are the assignee of takes a second person while \"Require review to close issues\" is on for this "
        + "project. Move it to In Review instead, and ask somebody to close it.";

    public Task<TrackerGate<TransitionOutcome>> MoveAsync(
        Guid userId, string key, Guid targetStatusId, CancellationToken cancellationToken) =>
        MoveAsync(userId, key, targetStatusId, null, cancellationToken);

    public async Task<TrackerGate<TransitionOutcome>> MoveAsync(
        Guid userId, string key, Guid targetStatusId, Guid? stackId, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.IssueTransitionSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue)
            {
                return new TrackerGate<TransitionOutcome>.Unreachable();
            }

            activity?.SetTag(TelemetryAttributes.ProjectId, issue.ProjectId);
            var gate = await GatedMoveAsync(userId, issue, targetStatusId, stackId, cancellationToken);
            for (var retry = 0; retry < StaleRetries && IsStale(gate) && db.Database.CurrentTransaction is null; retry++)
            {
                db.ChangeTracker.Clear();
                if (await db.LiveByKeyAsync(key, cancellationToken) is not { } current)
                {
                    return new TrackerGate<TransitionOutcome>.Unreachable();
                }

                gate = await GatedMoveAsync(userId, current, targetStatusId, stackId, cancellationToken);
            }

            if (gate is TrackerGate<TransitionOutcome>.Allowed allowed)
            {
                activity?.SetTag(TelemetryAttributes.Outcome, allowed.Value.GetType().Name.ToLowerInvariant());
            }

            return gate;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private Task<TrackerGate<TransitionOutcome>> GatedMoveAsync(
        Guid userId, IssueRow issue, Guid targetStatusId, Guid? stackId, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, issue.ProjectId, WriteIssue,
            project => ApplyAsync(userId, project, issue, targetStatusId, stackId, mayRejoin: true, cancellationToken),
            cancellationToken);

    private static bool IsStale(TrackerGate<TransitionOutcome> gate) =>
        gate is TrackerGate<TransitionOutcome>.Allowed { Value: TransitionOutcome.Stale };

    /// <summary>
    /// The move for a caller that has already passed the issue's gate and holds the issue: the write path of include and exclude,
    /// which join the caller's transaction. Refusals write nothing, except the close guard's history row.
    /// </summary>
    internal Task<TransitionOutcome> MoveGatedAsync(
        Guid userId, ProjectEntity project, IssueRow issue, Guid targetStatusId, CancellationToken cancellationToken) =>
        ApplyAsync(userId, project, issue, targetStatusId, null, mayRejoin: false, cancellationToken);

    private async Task<TransitionOutcome> ApplyAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        Guid targetStatusId,
        Guid? stackId,
        bool mayRejoin,
        CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        if (!await db.HoldMembershipOfAsync(issue, stackId, cancellationToken))
        {
            return new TransitionOutcome.Stale();
        }

        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var current = catalogue.Statuses[issue.StatusId];
        if (!catalogue.Statuses.TryGetValue(targetStatusId, out var target))
        {
            Count("unknown_status");
            return new TransitionOutcome.UnknownStatus();
        }

        // A status is always legal from itself and no row says so: a client retrying a lost response sees what it asked for.
        if (target.Id == current.Id)
        {
            return new TransitionOutcome.Moved(await views.ViewOfAsync(userId, issue, project, cancellationToken));
        }

        var done = IssueCatalogue.KindOf(target) == IssueStatusKind.DONE;
        if (done && CloseGuard.Binds(await db.ReviewSettingsAsync(project.Id, cancellationToken), issue, userId))
        {
            return await RefuseCloseAsync(userId, project, issue, target, transaction, cancellationToken);
        }

        if (await ChangeAsync(userId, project, issue, catalogue, current, target, stackId, mayRejoin, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        var view = await views.ViewOfAsync(userId, issue, project, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new TransitionOutcome.Moved(view);
    }

    /// <summary>
    /// The move of a pull request's delivery: the same workflow moves and release effect as a person's, with no permission gate and
    /// no actor. The close guard is not asked, since there is no mover to compare with the assignee; the caller applies it.
    /// Joins the caller's transaction; nothing is written when the answer is not <see cref="AutomatedMove.Moved"/>.
    /// </summary>
    internal async Task<AutomatedMove> MoveByAutomationAsync(
        ProjectEntity project, IssueRow issue, Guid targetStatusId, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        if (!catalogue.Statuses.TryGetValue(targetStatusId, out var target))
        {
            return AutomatedMove.UnknownStatus;
        }

        var current = catalogue.Statuses[issue.StatusId];
        if (target.Id == current.Id)
        {
            return AutomatedMove.Unchanged;
        }

        var refusal = await ChangeAsync(null, project, issue, catalogue, current, target, null, mayRejoin: true, cancellationToken);
        if (refusal is not null)
        {
            return refusal is TransitionOutcome.Stale ? AutomatedMove.Stale : AutomatedMove.NotAllowed;
        }

        await transaction.CommitAsync(cancellationToken);
        return AutomatedMove.Moved;
    }

    /// <summary>The workflow check, the release effect, the write and its history; the refusal, or null when the issue moved and saved.</summary>
    /// <param name="mayRejoin">
    /// False for the move a verdict or an include makes: a failed issue a verdict takes back to <c>DONE</c> has no fix.
    /// </param>
    private async Task<TransitionOutcome?> ChangeAsync(
        Guid? actorId,
        ProjectEntity project,
        IssueRow issue,
        IssueCatalogue catalogue,
        IssueStatusRow current,
        IssueStatusRow target,
        Guid? stackId,
        bool mayRejoin,
        CancellationToken cancellationToken)
    {
        var allowed = await db.Set<IssueTransitionRow>()
            .Where(move => move.FromStatusId == current.Id)
            .Select(move => move.ToStatusId)
            .ToListAsync(cancellationToken);
        if (TransitionRules.Refusal(current, target, allowed) is TransitionOutcome.NotAllowed refusal)
        {
            Count("not_allowed");
            return refusal with { Legal = TransitionRules.LegalNames(catalogue, allowed) };
        }

        var now = time.GetUtcNow();
        var before = IssuePlacement.Of(issue);
        var (dropRefusal, placement, stack) = await ReleaseEffectAsync(
            project.Id, issue, catalogue, current, target, before, stackId, cancellationToken);
        if (dropRefusal is not null)
        {
            return dropRefusal;
        }

        var rejoins = mayRejoin && ReleaseMembership.Enters(IssueCatalogue.RoleOf(current), IssueCatalogue.RoleOf(target))
            ? await packs.HoldFailedReleaseAsync(issue, cancellationToken)
            : null;
        var done = IssueCatalogue.KindOf(target) == IssueStatusKind.DONE;
        var wasBlocked = issue.BlockedAt is not null;
        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        issue.MoveTo(target.Id, done, placement, actorId, now);
        if (stackId is not null && stackId == placement.StackId && before.StackId != placement.StackId)
        {
            issue.MarkStack(SortingMarks.ByPerson(actorId, token.Token));
        }

        var moved = new JsonObject { ["key"] = issue.IssueKey, ["from"] = current.Name, ["to"] = target.Name };
        if (actorId is null)
        {
            moved["stackId"] = placement.StackId;
            moved["releaseId"] = placement.ReleaseId;
            moved["included"] = placement.Included;
        }

        audit.Record(project.Id, actorId, "issue.moved", "issue", issue.Id, moved, now);
        foreach (var (action, changes) in actorId is null ? [] : PlacementHistory.Entries(issue.IssueKey, before, placement, stack))
        {
            audit.Record(project.Id, actorId, action, "issue", issue.Id, changes, now);
        }

        if (done && wasBlocked)
        {
            audit.Record(
                project.Id, actorId, "issue.unblocked", "issue", issue.Id,
                new JsonObject { ["key"] = issue.IssueKey, ["cause"] = "done" }, now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new TransitionOutcome.Stale();
        }

        if (rejoins is { } releaseId)
        {
            await packs.FixRejoinedAsync(releaseId, issue, cancellationToken);
        }

        await afterCommit.RunAsync(
            db,
            _ =>
            {
                Count("moved");
                PlacementHistory.Count(before, placement);
                return Task.CompletedTask;
            },
            cancellationToken);
        return null;
    }

    /// <summary>
    /// Where the move leaves the issue's stack and release, and the stack's facts that decided it; or the refusal of a
    /// <paramref name="requestedStackId"/> (a board drop's), which only a move that enters the <c>DONE</c> role looks at.
    /// </summary>
    private async Task<(TransitionOutcome? Refusal, IssuePlacement Placement, StackFacts? Stack)> ReleaseEffectAsync(
        Guid projectId,
        IssueRow issue,
        IssueCatalogue catalogue,
        IssueStatusRow current,
        IssueStatusRow target,
        IssuePlacement before,
        Guid? requestedStackId,
        CancellationToken cancellationToken)
    {
        var from = IssueCatalogue.RoleOf(current);
        var to = IssueCatalogue.RoleOf(target);
        var release = await db.ReleaseSlotAsync(before.ReleaseId, cancellationToken);
        if (!ReleaseMembership.Enters(from, to))
        {
            return (null, ReleaseMembership.Effect(from, to, before, release, null), null);
        }

        var isEpic = IssueCatalogue.LevelOf(catalogue.Types[issue.TypeId]) == IssueLevel.EPIC;
        if (requestedStackId is { } requestedId)
        {
            var requested = await db.StackFactsAsync(projectId, requestedId, holding: true, cancellationToken);
            switch (StackDrop.Decide(isEpic, before, requested))
            {
                case StackDrop.Unknown:
                    Count("unknown_stack");
                    return (new TransitionOutcome.UnknownStack(), before, null);
                case StackDrop.Refused refused:
                    Count("placement_refused");
                    return (new TransitionOutcome.PlacementRefused(refused.Type, refused.Detail), before, null);
                case StackDrop.Use use:
                    return (null, ReleaseMembership.Effect(from, to, use.Placement, release, use.Stack), use.Stack);
            }
        }

        var stack = await db.StackForEntryAsync(projectId, isEpic, before, cancellationToken);
        return (null, ReleaseMembership.Effect(from, to, before, release, stack), stack);
    }

    /// <summary>The refusal is written to the issue's history: a Manager reading it later sees the policy work.</summary>
    private async Task<TransitionOutcome> RefuseCloseAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        IssueStatusRow target,
        WriteTransaction transaction,
        CancellationToken cancellationToken)
    {
        audit.Record(
            project.Id, userId, "issue.close_refused", "issue", issue.Id,
            new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["to"] = target.Name,
                ["reason"] = "review to close is on and you are the assignee",
            },
            time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        Count("close_refused");
        return new TransitionOutcome.CloseRefused(CloseRefusedDetail);
    }

    private static void Count(string outcome) =>
        TrackerTelemetry.Transitions.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
}

/// <summary>What <see cref="TransitionService.MoveByAutomationAsync"/> did: the status changed, was already the target, or was refused by the workflow or a lost write.</summary>
internal enum AutomatedMove
{
    Moved,
    Unchanged,
    NotAllowed,
    UnknownStatus,
    Stale,
}
