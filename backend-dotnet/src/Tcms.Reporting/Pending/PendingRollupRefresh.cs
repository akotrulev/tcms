namespace Tcms.Reporting.Pending;

internal sealed class PendingRollupRefresh : IRollupRefresh
{
    public Task<int> RefreshAsync(CancellationToken cancellationToken) => throw new NotImplementedException("B2");
}
