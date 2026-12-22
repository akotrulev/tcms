using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Sorting;

/// <summary>The reads sorting shares, ungated: the caller has passed the project gate.</summary>
internal static class SortingQueries
{
    /// <summary>Locks the rows until the caller's transaction ends. Ordered, so two callers cannot deadlock on each other.</summary>
    public static Task LockIssuesAsync(this TcmsDbContext db, IReadOnlyList<Guid> issueIds, CancellationToken cancellationToken)
    {
        var ids = issueIds.ToArray();
        return db.Database.ExecuteSqlAsync($"SELECT id FROM issue WHERE id = ANY({ids}) ORDER BY id FOR UPDATE", cancellationToken);
    }

    /// <summary>The live issues of the project that wait to be sorted.</summary>
    public static IQueryable<IssueRow> WaitingIssues(this TcmsDbContext db, Guid projectId) => db.LiveIssues().Where(issue =>
        issue.ProjectId == projectId && issue.SortRequestedAt != null && issue.SortAttempts < SortRequest.MaxAttempts);

    /// <summary>The releases the issues are in or target, by release id.</summary>
    public static async Task<IReadOnlyDictionary<Guid, ReleaseSlot>> ReleaseSlotsAsync(
        this TcmsDbContext db, IEnumerable<IssueRow> issues, CancellationToken cancellationToken)
    {
        var ids = issues.Select(issue => issue.ReleaseId).OfType<Guid>().Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, ReleaseSlot>();
        }

        var rows = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => ids.Contains(release.Id))
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(
            row => row.Id,
            row => new ReleaseSlot(row.Id, row.StackId, row.Version, Enum.Parse<Http.Contract.ReleaseStatus>(row.Status)));
    }

    public static ReleaseSlot? SlotOf(this IReadOnlyDictionary<Guid, ReleaseSlot> releases, IssueRow issue) =>
        issue.ReleaseId is { } id ? releases.GetValueOrDefault(id) : null;

    /// <summary>The project's stacks that are not archived, by id.</summary>
    public static async Task<IReadOnlyDictionary<Guid, string>> ActiveStackNamesAsync(
        this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.ProjectId == projectId && stack.ArchivedAt == null)
            .ToDictionaryAsync(stack => stack.Id, stack => stack.Name, cancellationToken);
}
