namespace Tcms.Execution.Ingestion;

/// <summary>Posting an automation report. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IIngestionService
{
    Task<IngestionWrite> IngestAsync(
        Guid userId, Guid projectId, IngestionBody? body, string? idempotencyKey, CancellationToken cancellationToken);
}
