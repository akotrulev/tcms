namespace Tcms.Reporting.Pending;

internal sealed class PendingReportJobService : IReportJobService
{
    public Task<ReportJobRequest> RequestAsync(
        Guid userId,
        Guid projectId,
        Guid? definitionId,
        string? type,
        string? format,
        string? parameters,
        string? idempotencyKey,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException("B7");
}
