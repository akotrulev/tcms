using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using DependencyRow = Tcms.Tracker.Persistence.IssueDependency;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Issues;

/// <summary>
/// Says that one issue needs another, and takes it back (plan 042). Both keys are resolved before any rule is asked: the needing
/// issue names the project the gate is applied to, and the other has to be a live issue of it. The rules are asked when a need is
/// added only. Each change is one history entry on each issue.
/// </summary>
internal sealed class IssueNeedService(
    TcmsDbContext db,
    ProjectScope scope,
    IssueViews views,
    TrackerAudit audit,
    ICompanyContext companyContext,
    TimeProvider time)
{
    public const string SameIssueType = "need-same-issue";
    public const string WithoutStackType = "need-without-stack";
    public const string SameStackType = "need-same-stack";

    private const string WriteIssue = "issue:write";
    private const string PairKey = "issue_dependency_pkey";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<IssueWrite> AddAsync(Guid userId, string key, string needsKey, CancellationToken cancellationToken) =>
        OnPairAsync(
            userId, key, needsKey,
            (project, issue, needed) => ApplyAddAsync(userId, project, issue, needed, cancellationToken),
            cancellationToken);

    public Task<IssueWrite> RemoveAsync(Guid userId, string key, string needsKey, CancellationToken cancellationToken) =>
        OnPairAsync(
            userId, key, needsKey,
            (project, issue, needed) => ApplyRemoveAsync(userId, project, issue, needed, cancellationToken),
            cancellationToken);

    /// <summary>Why <paramref name="needing"/> may not need <paramref name="needed"/>, or null when it may.</summary>
    internal static IssueWrite.Refused? Refusal(IssueRow needing, IssueRow needed)
    {
        if (needing.Id == needed.Id)
        {
            return new IssueWrite.Refused(SameIssueType, "An issue cannot need itself.");
        }

        var stackless = needing.StackId is null ? needing : needed.StackId is null ? needed : null;
        if (stackless is not null)
        {
            return new IssueWrite.Refused(
                WithoutStackType, $"{stackless.IssueKey} has no stack. Give it one first; an epic never has one.");
        }

        return needing.StackId == needed.StackId
            ? new IssueWrite.Refused(SameStackType, "Both issues are of one stack. An issue needs an issue of another stack.")
            : null;
    }

    private async Task<IssueWrite> OnPairAsync(
        Guid userId,
        string key,
        string needsKey,
        Func<ProjectEntity, IssueRow, IssueRow, Task<IssueWrite>> write,
        CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue)
        {
            return new IssueWrite.NotFound();
        }

        switch (await scope.GateAsync(userId, issue.ProjectId, WriteIssue, cancellationToken))
        {
            case TrackerGate<ProjectEntity>.Allowed allowed:
                return await db.LiveByKeyAsync(needsKey, cancellationToken) is { } needed && needed.ProjectId == issue.ProjectId
                    ? await write(allowed.Value, issue, needed)
                    : new IssueWrite.NotFound();
            case TrackerGate<ProjectEntity>.Denied:
                return new IssueWrite.Forbidden();
            default:
                return new IssueWrite.NotFound();
        }
    }

    /// <summary>A need that exists, or that another request added first, is answered as it stands and records nothing.</summary>
    private async Task<IssueWrite> ApplyAddAsync(
        Guid userId, ProjectEntity project, IssueRow issue, IssueRow needed, CancellationToken cancellationToken)
    {
        if (Refusal(issue, needed) is { } refusal)
        {
            return refusal;
        }

        if (!await LinkOf(issue, needed).AnyAsync(cancellationToken))
        {
            Link(project, userId, issue, needed, time.GetUtcNow());
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                CountAdded();
            }
            catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: PairKey })
            {
                db.ChangeTracker.Clear();
            }
        }

        return new IssueWrite.Updated(await views.ViewOfAsync(userId, issue, project, cancellationToken));
    }

    /// <summary>
    /// The need and its two history entries, added to the caller's unit of work. The caller has asked <see cref="Refusal"/>, and
    /// counts it with <see cref="CountAdded"/> once it has committed.
    /// </summary>
    internal void Link(ProjectEntity project, Guid userId, IssueRow issue, IssueRow needed, DateTimeOffset now)
    {
        db.Add(DependencyRow.Create(CompanyId, issue.Id, needed.Id, userId, now));
        Record(project, userId, "issue.need_added", issue, needed, now);
    }

    internal static void CountAdded() => Count("add");

    private async Task<IssueWrite> ApplyRemoveAsync(
        Guid userId, ProjectEntity project, IssueRow issue, IssueRow needed, CancellationToken cancellationToken)
    {
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        var removed = await LinkOf(issue, needed).ExecuteDeleteAsync(cancellationToken);
        if (removed > 0)
        {
            Record(project, userId, "issue.need_removed", issue, needed, time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        if (removed > 0)
        {
            Count("remove");
        }

        return new IssueWrite.Updated(await views.ViewOfAsync(userId, issue, project, cancellationToken));
    }

    private IQueryable<DependencyRow> LinkOf(IssueRow issue, IssueRow needed) =>
        db.Set<DependencyRow>().Where(link => link.IssueId == issue.Id && link.NeedsIssueId == needed.Id);

    private void Record(
        ProjectEntity project, Guid userId, string action, IssueRow issue, IssueRow needed, DateTimeOffset now)
    {
        audit.Record(
            project.Id, userId, action, "issue", issue.Id,
            new JsonObject { ["key"] = issue.IssueKey, ["needsKey"] = needed.IssueKey }, now);
        audit.Record(
            project.Id, userId, action, "issue", needed.Id,
            new JsonObject { ["key"] = needed.IssueKey, ["neededByKey"] = issue.IssueKey }, now);
    }

    private static void Count(string action) =>
        TrackerTelemetry.NeedsChanged.Add(1, new KeyValuePair<string, object?>(TrackerTelemetry.ActionTag, action));
}
