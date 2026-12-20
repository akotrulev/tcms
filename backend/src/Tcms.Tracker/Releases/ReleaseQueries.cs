using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>The reads of the Java <c>ReleaseRepository</c>. No company predicate: the named filter and RLS.</summary>
internal static class ReleaseQueries
{
    /// <summary>A project's releases in list order, untracked.</summary>
    public static Task<List<ReleaseRow>> ReleasesOfAsync(this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        db.ReleasesListedAsync(projectId, null, null, cancellationToken);

    /// <summary>
    /// A project's releases by their stack's position (archived stacks last), then Open, Cut, Closed, and within a state newest
    /// first by the computed version key, never the version text. Either filter narrows; both may be given.
    /// </summary>
    public static Task<List<ReleaseRow>> ReleasesListedAsync(
        this TcmsDbContext db, Guid projectId, Guid? stackId, ReleaseStatus? status, CancellationToken cancellationToken)
    {
        var wanted = status?.ToString();
        return (from release in db.Set<ReleaseRow>().AsNoTracking()
                join stack in db.Set<StackRow>().AsNoTracking() on release.StackId equals stack.Id
                where release.ProjectId == projectId
                    && (stackId == null || release.StackId == stackId)
                    && (wanted == null || release.Status == wanted)
                orderby stack.ArchivedAt != null,
                    stack.Position,
                    stack.Name,
                    stack.Id,
                    release.Status == nameof(ReleaseStatus.OPEN) ? 0 : release.Status == nameof(ReleaseStatus.CUT) ? 1 : 2,
                    release.SortKey descending,
                    release.Id
                select release)
            .ToListAsync(cancellationToken);
    }

    /// <summary>The release an id names in the caller's company, tracked, or null. Says nothing about reach.</summary>
    public static Task<ReleaseRow?> ReleaseByIdAsync(this TcmsDbContext db, Guid releaseId, CancellationToken cancellationToken) =>
        db.Set<ReleaseRow>().SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken);
}
