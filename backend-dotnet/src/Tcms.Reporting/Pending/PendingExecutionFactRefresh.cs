namespace Tcms.Reporting.Pending;

internal sealed class PendingExecutionFactRefresh : IExecutionFactRefresh
{
    public Task<int> RefreshAsync(CancellationToken cancellationToken) => throw new NotImplementedException("B2");
}
