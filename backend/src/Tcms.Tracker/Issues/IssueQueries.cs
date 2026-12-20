using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using SettingsEntity = Tcms.Project.Persistence.ProjectSettings;

namespace Tcms.Tracker.Issues;

/// <summary>
/// The Java <c>IssueRepository</c>'s five queries and its one lookup by key. None takes a company: that predicate is the named
/// filter's and RLS's.
/// </summary>
internal static class IssueQueries
{
    /// <summary>The issues not soft-deleted.</summary>
    public static IQueryable<IssueRow> LiveIssues(this TcmsDbContext db) => db.Set<IssueRow>().Where(issue => issue.DeletedAt == null);

    /// <summary>The live issue a key names in the caller's company, tracked, or null. Says nothing about reach.</summary>
    public static Task<IssueRow?> LiveByKeyAsync(this TcmsDbContext db, string key, CancellationToken cancellationToken) =>
        db.LiveIssues().SingleOrDefaultAsync(issue => issue.IssueKey == key, cancellationToken);

    /// <summary>The review settings in force for one project: its row, else the defaults. Ungated.</summary>
    public static async Task<ReviewSettings> ReviewSettingsAsync(
        this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken)
    {
        var stored = await db.Set<SettingsEntity>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.ProjectId == projectId, cancellationToken);
        return stored?.ToSettings() ?? SettingsEntity.Defaults;
    }

    /// <summary>Which of <paramref name="keys"/> this company owns. Soft-deleted issues count: <c>uq_issue_key</c> still holds theirs.</summary>
    public static async Task<IReadOnlyList<string>> ExistingKeysAsync(
        this TcmsDbContext db, IReadOnlyCollection<string> keys, CancellationToken cancellationToken) =>
        await db.Set<IssueRow>().Where(issue => keys.Contains(issue.IssueKey)).Select(issue => issue.IssueKey)
            .ToListAsync(cancellationToken);

    /// <summary>The issue a create with this <c>Idempotency-Key</c> already made in this project, deleted or not.</summary>
    public static Task<IssueRow?> ReplayAsync(
        this TcmsDbContext db, Guid projectId, string idempotencyKey, CancellationToken cancellationToken) =>
        db.Set<IssueRow>().AsNoTracking().SingleOrDefaultAsync(
            issue => issue.ProjectId == projectId && issue.CreatedIdempotencyKey == idempotencyKey, cancellationToken);

    /// <summary>
    /// One project's live issues under every filter of the work table, unordered: the sort spans names this query does not join.
    /// </summary>
    /// <param name="typeIds">The types at the asked level, or null for any.</param>
    /// <param name="parentId">The asked parent, or null for any.</param>
    public static IQueryable<IssueRow> Filtered(
        this IQueryable<IssueRow> live, Guid projectId, IssueFilter filter, IReadOnlyList<Guid>? typeIds, Guid? parentId)
    {
        var query = live.Where(issue => issue.ProjectId == projectId);
        if (typeIds is not null)
        {
            query = query.Where(issue => typeIds.Contains(issue.TypeId));
        }

        if (parentId is not null)
        {
            query = query.Where(issue => issue.ParentId == parentId);
        }

        if (filter.Unparented)
        {
            query = query.Where(issue => issue.ParentId == null);
        }

        if (filter.StatusIds.Count > 0)
        {
            query = query.Where(issue => filter.StatusIds.Contains(issue.StatusId));
        }

        if (filter.AssigneeIds.Count > 0)
        {
            query = query.Where(issue => issue.AssigneeId != null && filter.AssigneeIds.Contains(issue.AssigneeId.Value));
        }

        if (filter.AgentEligible is { } eligible)
        {
            query = query.Where(issue => issue.AgentEligible == eligible);
        }

        if (filter.ReleaseId is { } releaseId)
        {
            query = query.Where(issue => issue.ReleaseId == releaseId);
        }

        return query;
    }

    /// <summary>
    /// Moves every live issue off a status being removed. One statement, and it stamps neither <c>status_entered_at</c> nor
    /// <c>done_at</c>: nobody moved this work, the columns under it were reorganised.
    /// </summary>
    public static Task<int> ReassignStatusAsync(this TcmsDbContext db, Guid from, Guid to, CancellationToken cancellationToken) =>
        db.LiveIssues().Where(issue => issue.StatusId == from)
            .ExecuteUpdateAsync(set => set.SetProperty(issue => issue.StatusId, to), cancellationToken);

    /// <summary>Makes a blocked issue's remembered origin follow its neighbours (021 D-c). Run before the status row is deleted.</summary>
    public static Task<int> ReassignBlockedOriginAsync(
        this TcmsDbContext db, Guid from, Guid to, CancellationToken cancellationToken) =>
        db.Set<IssueRow>().Where(issue => issue.BlockedFromStatusId == from)
            .ExecuteUpdateAsync(set => set.SetProperty(issue => issue.BlockedFromStatusId, to), cancellationToken);
}
