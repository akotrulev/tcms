namespace Tcms.Repository.Health.Pending;

/// <summary>Plan 027 Q7's stand-in for B8's <c>ApprovalFacts</c>.</summary>
internal sealed class PendingApprovalFacts : IApprovalFacts
{
    public Task<int> RecomputeStaleApprovalAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B8");
}
