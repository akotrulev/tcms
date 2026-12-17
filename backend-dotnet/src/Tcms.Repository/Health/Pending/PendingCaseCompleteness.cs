namespace Tcms.Repository.Health.Pending;

/// <summary>Plan 027 Q7's stand-in for B8's <c>CaseCompleteness</c>.</summary>
internal sealed class PendingCaseCompleteness : ICaseCompleteness
{
    public Task<int> RecomputeIncompleteAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B8");
}
