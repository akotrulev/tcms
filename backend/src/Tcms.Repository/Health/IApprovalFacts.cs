namespace Tcms.Repository.Health;

/// <summary>The Java <c>ApprovalFacts</c>: <c>stale_approval</c>, an approved case edited past the version somebody signed.</summary>
public interface IApprovalFacts
{
    Task<int> RecomputeStaleApprovalAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
