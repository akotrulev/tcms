namespace Tcms.Execution.Persistence;

public sealed partial class IngestionJob
{
    /// <summary>A report that was read, matched and written. A job is written once and never edited.</summary>
    /// <param name="id">The caller's, because <paramref name="rawStorageKey"/> is built from it.</param>
    /// <param name="runId">Null when nothing matched, so no run was made or used.</param>
    internal static IngestionJob Completed(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid? runId,
        string format,
        string idempotencyKey,
        string rawPayload,
        string rawStorageKey,
        int matchedCount,
        int unmatchedCount,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            RunId = runId,
            Format = format,
            IdempotencyKey = idempotencyKey,
            RawPayload = rawPayload,
            RawStorageKey = rawStorageKey,
            Status = IngestionStatuses.Completed,
            MatchedCount = matchedCount,
            UnmatchedCount = unmatchedCount,
            CreatedAt = now.UtcDateTime,
        };

    /// <summary>
    /// A report that could not be read. It carries the key and consumes nothing — only completed jobs are unique by it — so the
    /// corrected retry under the same key ingests.
    /// </summary>
    internal static IngestionJob Failed(
        Guid id,
        Guid companyId,
        Guid projectId,
        string format,
        string idempotencyKey,
        string rawStorageKey,
        string error,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Format = format,
            IdempotencyKey = idempotencyKey,
            RawStorageKey = rawStorageKey,
            Status = IngestionStatuses.Failed,
            Error = error,
            CreatedAt = now.UtcDateTime,
        };
}
