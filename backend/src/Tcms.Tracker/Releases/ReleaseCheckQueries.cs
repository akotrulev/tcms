using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>The reads of <c>release_check</c>. A row's id is a UUIDv7, so the newest id is the current row.</summary>
internal static class ReleaseCheckQueries
{
    /// <summary>The verdicts on one issue in one release, newest first.</summary>
    public static IQueryable<ReleaseCheckRow> VerdictsOf(this TcmsDbContext db, Guid releaseId, Guid issueId) =>
        db.Set<ReleaseCheckRow>().AsNoTracking()
            .Where(check => check.ReleaseId == releaseId && check.IssueId == issueId)
            .OrderByDescending(check => check.Id);

    /// <summary>Every verdict on one issue, in every release, newest first.</summary>
    public static IQueryable<ReleaseCheckRow> VerdictsOn(this TcmsDbContext db, Guid issueId) =>
        db.Set<ReleaseCheckRow>().AsNoTracking()
            .Where(check => check.IssueId == issueId)
            .OrderByDescending(check => check.Id);

    /// <summary>The smoke tests of one release, newest first.</summary>
    public static IQueryable<ReleaseCheckRow> SmokeTestsOf(this TcmsDbContext db, Guid releaseId) =>
        db.Set<ReleaseCheckRow>().AsNoTracking()
            .Where(check => check.ReleaseId == releaseId && check.IssueId == null)
            .OrderByDescending(check => check.Id);

    /// <summary>
    /// The smoke test that counts: the newest one recorded since the release was marked as in production. Null when there is
    /// none or the release is not in production, so undoing the mark leaves the earlier ones behind it.
    /// </summary>
    public static async Task<ReleaseCheckRow?> CurrentSmokeTestRowAsync(
        this TcmsDbContext db, ReleaseRow release, CancellationToken cancellationToken) =>
        release.ProductionAt is { } marked
            ? await db.SmokeTestsOf(release.Id).Where(check => check.CreatedAt >= marked)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

    /// <summary>
    /// Which of the issues failed in which of the releases: those whose newest verdict there is a failure, in one query.
    /// </summary>
    public static async Task<IReadOnlySet<(Guid ReleaseId, Guid IssueId)>> FailedInAsync(
        this TcmsDbContext db,
        IReadOnlyCollection<Guid> issueIds,
        IReadOnlyCollection<Guid> releaseIds,
        CancellationToken cancellationToken)
    {
        if (releaseIds.Count == 0)
        {
            return new HashSet<(Guid, Guid)>();
        }

        var newest = await db.Set<ReleaseCheckRow>().AsNoTracking()
            .Where(check => check.IssueId != null
                && issueIds.Contains(check.IssueId.Value)
                && releaseIds.Contains(check.ReleaseId))
            .GroupBy(check => new { check.ReleaseId, check.IssueId })
            .Select(checks => checks.OrderByDescending(check => check.Id).First())
            .ToListAsync(cancellationToken);
        return newest
            .Where(check => check.Outcome == TestVerdictResult.FAIL)
            .Select(check => (check.ReleaseId, check.IssueId.GetValueOrDefault()))
            .ToHashSet();
    }

    /// <summary>The current verdict of every issue the release has one for, by issue, in one query.</summary>
    public static async Task<IReadOnlyDictionary<Guid, ReleaseCheckRow>> CurrentVerdictsAsync(
        this TcmsDbContext db, Guid releaseId, CancellationToken cancellationToken) =>
        (await db.CurrentVerdictsAsync([releaseId], cancellationToken))[releaseId]
            .ToDictionary(check => check.IssueId.GetValueOrDefault());

    /// <summary>The current verdicts of each of the releases, by release id, in one query.</summary>
    public static async Task<ILookup<Guid, ReleaseCheckRow>> CurrentVerdictsAsync(
        this TcmsDbContext db, IReadOnlyCollection<Guid> releaseIds, CancellationToken cancellationToken) =>
        (await db.Set<ReleaseCheckRow>().AsNoTracking()
                .Where(check => releaseIds.Contains(check.ReleaseId) && check.IssueId != null)
                .GroupBy(check => new { check.ReleaseId, check.IssueId })
                .Select(checks => checks.OrderByDescending(check => check.Id).First())
                .ToListAsync(cancellationToken))
            .ToLookup(check => check.ReleaseId);

    /// <summary>The newest verdict of each of the issues that has one, whichever release it was recorded in, in one query.</summary>
    public static Task<IReadOnlyDictionary<Guid, ReleaseCheckRow>> LatestVerdictsAsync(
        this TcmsDbContext db, IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken) =>
        NewestByIssueAsync(
            db.Set<ReleaseCheckRow>().AsNoTracking()
                .Where(check => check.IssueId != null && issueIds.Contains(check.IssueId.Value)),
            cancellationToken);

    private static async Task<IReadOnlyDictionary<Guid, ReleaseCheckRow>> NewestByIssueAsync(
        IQueryable<ReleaseCheckRow> verdicts, CancellationToken cancellationToken)
    {
        var rows = await verdicts
            .GroupBy(check => check.IssueId)
            .Select(checks => checks.OrderByDescending(check => check.Id).First())
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(check => check.IssueId.GetValueOrDefault());
    }
}
