namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q1's stand-in until B3 ports the projection.</summary>
internal sealed class PendingIssueFactProjection : IIssueFactProjection
{
    public Task<int> RefreshAsync(CancellationToken cancellationToken) => throw new NotImplementedException("B3");
}
