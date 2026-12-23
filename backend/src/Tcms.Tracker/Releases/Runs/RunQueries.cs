using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using RunbookRunIssueRow = Tcms.Tracker.Persistence.RunbookRunIssue;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>What runs reported on issues, when the issues were last answered and what runs are numbered, each in one query.</summary>
internal static class RunQueries
{
    public static async Task<ILookup<Guid, ReportedRun>> ReportedRunsAsync(
        this TcmsDbContext db, Guid releaseId, IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken) =>
        (await db.RunReportsAsync(releaseId, issueIds, cancellationToken))
            .SelectMany(issue => issue.Select(report => (IssueId: issue.Key, report.Reported)))
            .ToLookup(report => report.IssueId, report => report.Reported);

    /// <summary>What each finished run of the release reported on each of the issues, with the run it was.</summary>
    public static async Task<ILookup<Guid, RunReport>> RunReportsAsync(
        this TcmsDbContext db, Guid releaseId, IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        var rows = await db.Set<RunbookRunIssueRow>().AsNoTracking()
            .Where(row => issueIds.Contains(row.IssueId))
            .Join(
                db.Set<RunbookRunRow>().Where(
                    run => run.ReleaseId == releaseId && run.Status == nameof(RunbookRunStatus.FINISHED)),
                row => row.RunId,
                run => run.Id,
                (row, run) => new { row.IssueId, row.RunId, run.Number, run.FinishedAt, row.Result, row.Checked, row.Waiting })
            .ToListAsync(cancellationToken);
        return rows.ToLookup(
            row => row.IssueId,
            row => new RunReport(
                row.RunId,
                row.Number,
                row.Checked is null ? null : Enum.Parse<CheckedSurface>(row.Checked),
                new ReportedRun(
                    row.FinishedAt.GetValueOrDefault(),
                    Enum.Parse<RunIssueResult>(row.Result),
                    row.Waiting is null ? null : Enum.Parse<RunWaitingReason>(row.Waiting))));
    }

    /// <summary>The number of each of the runs, by id.</summary>
    public static async Task<IReadOnlyDictionary<Guid, int>> RunNumbersAsync(
        this TcmsDbContext db, IReadOnlyCollection<Guid> runIds, CancellationToken cancellationToken) =>
        await db.Set<RunbookRunRow>().AsNoTracking()
            .Where(run => runIds.Contains(run.Id))
            .ToDictionaryAsync(run => run.Id, run => run.Number, cancellationToken);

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
