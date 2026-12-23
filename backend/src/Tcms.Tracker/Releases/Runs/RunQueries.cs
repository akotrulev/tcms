using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using RunbookRunIssueRow = Tcms.Tracker.Persistence.RunbookRunIssue;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>What finished runs reported on issues, and when the issues were last answered, each in one query.</summary>
internal static class RunQueries
{
    public static async Task<ILookup<Guid, ReportedRun>> ReportedRunsAsync(
        this TcmsDbContext db, Guid releaseId, IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        var rows = await db.Set<RunbookRunIssueRow>().AsNoTracking()
            .Where(row => issueIds.Contains(row.IssueId))
            .Join(
                db.Set<RunbookRunRow>().Where(
                    run => run.ReleaseId == releaseId && run.Status == nameof(RunbookRunStatus.FINISHED)),
                row => row.RunId,
                run => run.Id,
                (row, run) => new { row.IssueId, run.FinishedAt, row.Result, row.Waiting })
            .ToListAsync(cancellationToken);
        return rows.ToLookup(
            row => row.IssueId,
            row => new ReportedRun(
                row.FinishedAt.GetValueOrDefault(),
                Enum.Parse<RunIssueResult>(row.Result),
                row.Waiting is null ? null : Enum.Parse<RunWaitingReason>(row.Waiting)));
    }

    /// <summary>When each of the issues that has a verdict or a clear in the release last got one.</summary>
    public static async Task<IReadOnlyDictionary<Guid, DateTime>> AnsweredAtAsync(
        this TcmsDbContext db, Guid releaseId, IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken) =>
        await db.Set<ReleaseCheckRow>().AsNoTracking()
            .Where(check => check.ReleaseId == releaseId
                && check.IssueId != null
                && issueIds.Contains(check.IssueId.Value))
            .GroupBy(check => check.IssueId!.Value)
            .Select(checks => new { IssueId = checks.Key, At = checks.Max(check => check.CreatedAt) })
            .ToDictionaryAsync(newest => newest.IssueId, newest => newest.At, cancellationToken);
}
