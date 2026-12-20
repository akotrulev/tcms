using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>The reads of the Java <c>ReleaseRepository</c>. No company predicate: the named filter and RLS.</summary>
internal static class ReleaseQueries
{
    /// <summary>A project's releases in release-key order, untracked.</summary>
    public static Task<List<ReleaseRow>> ReleasesOfAsync(this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => release.ProjectId == projectId)
            .OrderBy(release => release.SortKey).ThenBy(release => release.Id)
            .ToListAsync(cancellationToken);

    /// <summary>The release an id names in the caller's company, tracked, or null. Says nothing about reach.</summary>
    public static Task<ReleaseRow?> ReleaseByIdAsync(this TcmsDbContext db, Guid releaseId, CancellationToken cancellationToken) =>
        db.Set<ReleaseRow>().SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken);
}
