using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;
using IngestionJobRow = Tcms.Execution.Persistence.IngestionJob;
using IngestionJobView = Tcms.Http.Contract.IngestionJob;

namespace Tcms.Execution.Ingestion;

/// <summary>
/// The ingestion history — the Java <c>IngestionReadService</c>. The gate is reach alone: there is no read key for an
/// ingestion, and the upload is the evidence behind results a member already reads.
/// </summary>
internal sealed class IngestionReadService(TcmsDbContext db, ProjectScope scope, IRawReportStore rawReports)
{
    /// <summary>Newest first; null when the caller may not see the project. Never selects <c>raw_payload</c>.</summary>
    public async Task<IReadOnlyList<IngestionJobSummary>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        // backend/src/main/java/com/tcms/execution/IngestionJobRepository.java:68. The id breaks the tie of one instant.
        var rows = await db.Set<IngestionJobRow>().AsNoTracking()
            .Where(job => job.ProjectId == projectId)
            .OrderByDescending(job => job.CreatedAt)
            .ThenByDescending(job => job.Id)
            .Select(job => new { job.Id, job.Status, job.Format, job.RunId, job.MatchedCount, job.UnmatchedCount, job.CreatedAt })
            .ToListAsync(cancellationToken);
        var runIds = rows.Select(row => row.RunId).OfType<Guid>().Distinct().ToList();
        var runKeys = await db.LiveRuns(projectId)
            .Where(run => runIds.Contains(run.Id))
            .ToDictionaryAsync(run => run.Id, run => run.Key, cancellationToken);
        return
        [
            .. rows.Select(row => new IngestionJobSummary(
                Instant.Of(row.CreatedAt),
                ContractEnum.Parse<ReportFormat>(row.Format),
                row.Id,
                row.MatchedCount,
                row.RunId,
                row.RunId is { } runId ? runKeys.GetValueOrDefault(runId) : null,
                ContractEnum.Parse<IngestionStatus>(row.Status),
                row.UnmatchedCount)),
        ];
    }

    /// <summary>Null for every way the job is unreachable: one bodiless 404.</summary>
    public async Task<IngestionJobView?> FindOneAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken)
    {
        if (await JobAsync(userId, projectId, jobId, cancellationToken) is not { } job)
        {
            return null;
        }

        var runKey = job.RunId is { } runId
            ? await db.LiveRuns(projectId).Where(run => run.Id == runId).Select(run => run.Key).SingleOrDefaultAsync(cancellationToken)
            : null;
        return IngestionViews.Of(job, runKey, IngestionPayload.Unmatched(job.RawPayload));
    }

    /// <summary>
    /// The verbatim upload, or null: unreachable, not this project's, never stored and no longer stored are one answer. The
    /// name is made of server values only, as it goes into a response header.
    /// </summary>
    public async Task<RawReportDownload?> OpenReportAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken)
    {
        if (await JobAsync(userId, projectId, jobId, cancellationToken) is not { RawStorageKey: { } storageKey } job
            || rawReports.Open(storageKey) is not { } blob)
        {
            return null;
        }

        var (suffix, contentType) = RawReportDownload.DialectOf(ContractEnum.Parse<ReportFormat>(job.Format));
        return new RawReportDownload($"ingestion-{job.Id:D}{suffix}", contentType, blob);
    }

    private async Task<IngestionJobRow?> JobAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            // backend/src/main/java/com/tcms/execution/IngestionJobRepository.java:83
            ? await db.Set<IngestionJobRow>().AsNoTracking()
                .SingleOrDefaultAsync(job => job.ProjectId == projectId && job.Id == jobId, cancellationToken)
            : null;
}
