namespace Tcms.Reporting.Pending;

internal sealed class PendingReportJobRunner : IReportJobRunner
{
    public Task<int> RunPendingJobsAsync(CancellationToken cancellationToken) => throw new NotImplementedException("B7");
}
