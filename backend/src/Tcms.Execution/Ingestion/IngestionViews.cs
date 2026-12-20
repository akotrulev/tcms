using Tcms.Http;
using Tcms.Http.Contract;
using IngestionJobRow = Tcms.Execution.Persistence.IngestionJob;
using IngestionJobView = Tcms.Http.Contract.IngestionJob;

namespace Tcms.Execution.Ingestion;

/// <summary>One job as the wire serves it, the same from the post and from the read.</summary>
internal static class IngestionViews
{
    /// <summary>
    /// The names a response carries: a first integration matches nothing, so the whole list is the common case at its largest.
    /// <c>unmatchedCount</c> holds the true total.
    /// </summary>
    public const int UnmatchedNamesServed = 50;

    public static IngestionJobView Of(IngestionJobRow job, string? runKey, IReadOnlyList<UnmatchedTest> unmatched) =>
        new(
            Instant.Of(job.CreatedAt),
            ContractEnum.Parse<ReportFormat>(job.Format),
            job.Id,
            job.MatchedCount,
            ReportUrl(job.ProjectId, job.Id, job.RawStorageKey),
            job.RunId,
            runKey,
            ContractEnum.Parse<IngestionStatus>(job.Status),
            [.. unmatched.Take(UnmatchedNamesServed)],
            job.UnmatchedCount);

    /// <summary>Null when nothing was stored: a link that 404s is a button a client would draw.</summary>
    public static string? ReportUrl(Guid projectId, Guid jobId, string? rawStorageKey) =>
        rawStorageKey is null ? null : $"/api/v1/projects/{projectId:D}/ingestions/{jobId:D}/report";
}
