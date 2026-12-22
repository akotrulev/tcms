using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;

namespace Tcms.Tracker.Releases;

/// <summary>The reads of <c>release_check</c>. A row's id is a UUIDv7, so the newest id is the current row.</summary>
internal static class ReleaseCheckQueries
{
    /// <summary>The verdicts on one issue in one release, newest first.</summary>
    public static IQueryable<ReleaseCheckRow> VerdictsOf(this TcmsDbContext db, Guid releaseId, Guid issueId) =>
        db.Set<ReleaseCheckRow>().AsNoTracking()
            .Where(check => check.ReleaseId == releaseId && check.IssueId == issueId)
            .OrderByDescending(check => check.Id);

    /// <summary>The current verdict of every issue the release has one for, by issue, in one query.</summary>
    public static async Task<IReadOnlyDictionary<Guid, ReleaseCheckRow>> CurrentVerdictsAsync(
        this TcmsDbContext db, Guid releaseId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<ReleaseCheckRow>().AsNoTracking()
            .Where(check => check.ReleaseId == releaseId && check.IssueId != null)
            .GroupBy(check => check.IssueId)
            .Select(checks => checks.OrderByDescending(check => check.Id).First())
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(check => check.IssueId.GetValueOrDefault());
    }
}
