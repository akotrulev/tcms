using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using JobRow = Tcms.Reporting.Persistence.ReportJob;

namespace Tcms.Reporting;

/// <summary>
/// A job's moves after it was queued, each one conditional <c>UPDATE</c> on the state it moves from, so a second worker or a
/// late finisher changes nothing instead of overwriting: the Java <c>ReportJob.claim</c>, <c>complete</c> and <c>fail</c>.
/// </summary>
internal static class ReportJobRows
{
    /// <summary>
    /// The oldest pending job of the company in context, now <c>RUNNING</c>, or null when none is waiting.
    /// <c>attempts</c> moves here and not on failure, so a job that takes the process down with it still counts.
    /// </summary>
    public static async Task<Guid?> ClaimOldestJobAsync(this TcmsDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var instant = now.UtcDateTime;
        while (true)
        {
            var oldest = await db.Set<JobRow>().AsNoTracking()
                .Where(job => job.Status == JobRow.Pending)
                .OrderBy(job => job.RequestedAt)
                .ThenBy(job => job.Id)
                .Select(job => (Guid?)job.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (oldest is not { } jobId)
            {
                return null;
            }

            var claimed = await db.Set<JobRow>()
                .Where(job => job.Id == jobId && job.Status == JobRow.Pending)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(job => job.Status, JobRow.Running)
                        .SetProperty(job => job.Attempts, job => job.Attempts + 1)
                        .SetProperty(job => job.StartedAt, instant),
                    cancellationToken);
            if (claimed == 1)
            {
                return jobId;
            }
        }
    }

    /// <summary>Both artifact ids and the status in one statement: a completed job always has its downloads.</summary>
    /// <returns>0 when the job is no longer <c>RUNNING</c>.</returns>
    public static Task<int> CompleteJobAsync(
        this TcmsDbContext db, Guid jobId, Guid artifactId, Guid modelArtifactId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var instant = now.UtcDateTime;
        return db.Set<JobRow>()
            .Where(job => job.Id == jobId && job.Status == JobRow.Running)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(job => job.Status, JobRow.Completed)
                    .SetProperty(job => job.ArtifactId, artifactId)
                    .SetProperty(job => job.ModelArtifactId, modelArtifactId)
                    .SetProperty(job => job.FinishedAt, instant),
                cancellationToken);
    }

    /// <param name="db">The context, with the company set.</param>
    /// <param name="jobId">The claimed job.</param>
    /// <param name="reason">Served to the client on the poll, so a sentence about the report and never an exception's text.</param>
    /// <param name="now">When it ended.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>0 when the job is no longer <c>RUNNING</c>.</returns>
    public static Task<int> FailJobAsync(
        this TcmsDbContext db, Guid jobId, string reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var instant = now.UtcDateTime;
        return db.Set<JobRow>()
            .Where(job => job.Id == jobId && job.Status == JobRow.Running)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(job => job.Status, JobRow.Failed)
                    .SetProperty(job => job.Error, reason)
                    .SetProperty(job => job.FinishedAt, instant),
                cancellationToken);
    }
}
