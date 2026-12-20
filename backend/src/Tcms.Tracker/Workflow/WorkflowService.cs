using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Issues;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTransitionRow = Tcms.Tracker.Persistence.IssueTransition;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Workflow;

/// <summary>
/// The Java <c>WorkflowService</c>. The replacement is the whole document, because reordering is a statement about the set; it
/// neither removes a status that issues hold nor leaves the project without a <c>DONE</c> one. The read is gated on visibility
/// alone: every screen with a status picker needs it.
/// </summary>
internal sealed class WorkflowService(
    TcmsDbContext db,
    ProjectScope scope,
    TrackerAudit audit,
    BoardConfigService boards,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids)
    : IWorkflowService
{
    private const string EditWorkflow = "project:settings";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<ProjectWorkflow?> WorkflowAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.VisibleAsync(userId, projectId, cancellationToken) is { } project
            ? await ViewOfAsync(project.Id, cancellationToken)
            : null;

    public Task<TrackerGate<WorkflowOutcome>> ReplaceAsync(
        Guid userId, Guid projectId, WorkflowSubmission submitted, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, EditWorkflow,
            project => ApplyReplaceAsync(userId, project, submitted, cancellationToken), cancellationToken);

    public Task<TrackerGate<WorkflowOutcome>> RemoveStatusAsync(
        Guid userId, Guid projectId, Guid statusId, Guid? reassignToStatusId, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, EditWorkflow,
            project => ApplyRemovalAsync(userId, project, statusId, reassignToStatusId, cancellationToken), cancellationToken);

    private async Task<WorkflowOutcome> ApplyReplaceAsync(
        Guid userId, ProjectEntity project, WorkflowSubmission submitted, CancellationToken cancellationToken)
    {
        if (WorkflowRules.Refusal(submitted) is { } refused)
        {
            return refused;
        }

        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        var stored = await StatusesAsync(project.Id, cancellationToken);
        var kept = submitted.Statuses.Select(status => status.Id).OfType<Guid>().ToHashSet();
        var removed = stored.Where(status => !kept.Contains(status.Id)).ToList();
        if (await FirstHeldAsync(removed, cancellationToken) is { } held)
        {
            return held;
        }

        foreach (var status in stored.Where(status => status.Blocking))
        {
            status.ClearBlocking();
        }

        await db.SaveChangesAsync(cancellationToken);
        var (live, arrived) = Upsert(project.Id, stored, submitted.Statuses);
        await db.SaveChangesAsync(cancellationToken);

        // Before the removals: the neighbour is the one in the submitted order, and a status arriving has no database event.
        foreach (var (created, insertedAfterId) in arrived)
        {
            await boards.ClaimNewStatusAsync(project.Id, created, insertedAfterId, cancellationToken);
        }

        // Transitions before statuses: they point at them. All are deleted and the submitted set written, as the document is.
        await db.Set<IssueTransitionRow>().Where(move => move.ProjectId == project.Id).ExecuteDeleteAsync(cancellationToken);
        db.RemoveRange(removed);
        foreach (var move in WorkflowRules.Moves(submitted.Transitions, live))
        {
            db.Add(IssueTransitionRow.Allow(CompanyId, project.Id, move.FromStatusId, move.ToStatusId));
        }

        await ApplyTypesAsync(project.Id, submitted.Types, cancellationToken);
        audit.Record(
            project.Id, userId, "issue.workflow_replaced", "project", project.Id,
            new JsonObject { ["statuses"] = submitted.Statuses.Count }, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        var view = await ViewOfAsync(project.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new WorkflowOutcome.Replaced(view);
    }

    /// <summary>The first status, in workflow order, that is being removed while live issues are in it.</summary>
    private async Task<WorkflowOutcome.StatusInUse?> FirstHeldAsync(
        IReadOnlyList<IssueStatusRow> removed, CancellationToken cancellationToken)
    {
        var removedIds = removed.Select(status => status.Id).ToList();
        var held = await db.LiveIssues()
            .Where(issue => removedIds.Contains(issue.StatusId))
            .GroupBy(issue => issue.StatusId)
            .Select(group => new { StatusId = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(row => row.StatusId, row => row.Count, cancellationToken);
        return removed.FirstOrDefault(status => held.ContainsKey(status.Id)) is { } first
            ? new WorkflowOutcome.StatusInUse(first.Name, held[first.Id])
            : null;
    }

    /// <summary>
    /// Renames and renumbers the stored statuses the document keeps and adds its new ones; answers the live ids, and each new
    /// status with the one it was placed after in the submitted order (null when it was placed first).
    /// </summary>
    private (HashSet<Guid> Live, IReadOnlyList<(IssueStatusRow Created, Guid? InsertedAfterId)> Arrived) Upsert(
        Guid projectId, IReadOnlyList<IssueStatusRow> stored, IReadOnlyList<SubmittedStatus> submitted)
    {
        var byId = stored.ToDictionary(status => status.Id);
        var live = new HashSet<Guid>();
        var arrived = new List<(IssueStatusRow, Guid?)>();
        Guid? previous = null;
        for (var position = 0; position < submitted.Count; position++)
        {
            var status = submitted[position];
            var name = status.Name.Trim();
            if (status.Id is { } id && byId.TryGetValue(id, out var existing))
            {
                existing.Redefine(name, status.Kind, position, status.Blocking);
            }
            else
            {
                existing = IssueStatusRow.Create(ids.NewId(), CompanyId, projectId, name, status.Kind, position, status.Blocking);
                db.Add(existing);
                arrived.Add((existing, previous));
            }

            live.Add(existing.Id);
            previous = existing.Id;
        }

        return (live, arrived);
    }

    /// <summary>Renames, reorders and adds types. None is removed: every issue points at one.</summary>
    private async Task ApplyTypesAsync(Guid projectId, IReadOnlyList<IssueTypeRef> submitted, CancellationToken cancellationToken)
    {
        var stored = await db.Set<IssueTypeEntity>()
            .Where(type => type.ProjectId == projectId)
            .ToDictionaryAsync(type => type.Id, cancellationToken);
        var position = 0;
        foreach (var type in submitted.Where(type => !string.IsNullOrWhiteSpace(type.Name)))
        {
            if (stored.TryGetValue(type.Id, out var existing))
            {
                existing.Rename(type.Name.Trim(), position);
            }
            else
            {
                db.Add(IssueTypeEntity.Create(
                    ids.NewId(), CompanyId, projectId, type.Name.Trim(), type.Level, type.CountsTowardCompletion, position));
            }

            position++;
        }
    }

    private async Task<WorkflowOutcome> ApplyRemovalAsync(
        Guid userId, ProjectEntity project, Guid statusId, Guid? reassignToStatusId, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        var live = await StatusesAsync(project.Id, cancellationToken);
        if (live.FirstOrDefault(status => status.Id == statusId) is not { } removed)
        {
            return new WorkflowOutcome.Invalid(FieldErrors.One("statusId", "This project has no such status."));
        }

        if (live.FirstOrDefault(status => status.Id == reassignToStatusId && status.Id != statusId) is not { } destination)
        {
            return new WorkflowOutcome.Invalid(FieldErrors.One(
                "reassignToStatusId", "Name another of this project's statuses for these issues to move to."));
        }

        if (IssueCatalogue.KindOf(removed) == IssueStatusKind.DONE
            && live.Count(status => IssueCatalogue.KindOf(status) == IssueStatusKind.DONE) == 1)
        {
            return new WorkflowOutcome.LastDoneStatus();
        }

        var moved = await db.ReassignStatusAsync(statusId, destination.Id, cancellationToken);
        // Before the delete, which would null the remembered origin of a blocked issue.
        await db.ReassignBlockedOriginAsync(statusId, destination.Id, cancellationToken);
        await db.Set<IssueTransitionRow>()
            .Where(move => move.FromStatusId == statusId || move.ToStatusId == statusId)
            .ExecuteDeleteAsync(cancellationToken);
        db.Remove(removed);
        audit.Record(
            project.Id, userId, "issue.status_removed", "project", project.Id,
            new JsonObject { ["status"] = removed.Name, ["movedIssues"] = moved }, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new WorkflowOutcome.Removed();
    }

    private Task<List<IssueStatusRow>> StatusesAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<IssueStatusRow>()
            .Where(status => status.ProjectId == projectId)
            .OrderBy(status => status.Position).ThenBy(status => status.Id)
            .ToListAsync(cancellationToken);

    private async Task<ProjectWorkflow> ViewOfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var statuses = await StatusesAsync(projectId, cancellationToken);
        var types = await db.Set<IssueTypeEntity>().AsNoTracking()
            .Where(type => type.ProjectId == projectId)
            .OrderBy(type => type.Position).ThenBy(type => type.Id)
            .ToListAsync(cancellationToken);
        var moves = await db.Set<IssueTransitionRow>().AsNoTracking()
            .Where(move => move.ProjectId == projectId)
            .OrderBy(move => move.FromStatusId).ThenBy(move => move.ToStatusId)
            .Select(move => new Transitions(move.FromStatusId, move.ToStatusId))
            .ToListAsync(cancellationToken);
        return new ProjectWorkflow(
            projectId,
            statuses.Select(IssueCatalogue.Ref).ToList(),
            moves,
            types.Select(IssueCatalogue.Ref).ToList());
    }
}
