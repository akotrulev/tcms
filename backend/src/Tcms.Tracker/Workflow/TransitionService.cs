using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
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
    ICompanyContext companyContext,
    TimeProvider time) : ITransitionService
{
    private const string WriteIssue = "issue:write";

    private const string CloseRefusedDetail =
        "Closing an issue you are the assignee of takes a second person while \"Require review to close issues\" is on for this "
        + "project. Move it to In Review instead, and ask somebody to close it.";

    public async Task<TrackerGate<TransitionOutcome>> MoveAsync(
        Guid userId, string key, Guid targetStatusId, CancellationToken cancellationToken)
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
            var gate = await scope.GatedAsync(
                userId, issue.ProjectId, WriteIssue,
                project => ApplyAsync(userId, project, issue, targetStatusId, cancellationToken), cancellationToken);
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

    private async Task<TransitionOutcome> ApplyAsync(
        Guid userId, ProjectEntity project, IssueRow issue, Guid targetStatusId, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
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

        var allowed = await db.Set<IssueTransitionRow>()
            .Where(move => move.FromStatusId == current.Id)
            .Select(move => move.ToStatusId)
            .ToListAsync(cancellationToken);
        if (TransitionRules.Refusal(current, target, issue.BlockedFromStatusId, allowed) is { } refusal)
        {
            Count(refusal is TransitionOutcome.BlockingFromDone ? "blocking_from_done" : "not_allowed");
            return refusal;
        }

        var now = time.GetUtcNow();
        await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
        issue.MoveTo(target.Id, done, target.Blocking, userId, now);
        audit.Record(
            project.Id, userId, "issue.moved", "issue", issue.Id,
            new JsonObject { ["key"] = issue.IssueKey, ["from"] = current.Name, ["to"] = target.Name }, now);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new TransitionOutcome.Stale();
        }

        var view = await views.ViewOfAsync(userId, issue, project, cancellationToken);
        await afterCommit.RunAsync(
            db,
            _ =>
            {
                Count("moved");
                return Task.CompletedTask;
            },
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new TransitionOutcome.Moved(view);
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
