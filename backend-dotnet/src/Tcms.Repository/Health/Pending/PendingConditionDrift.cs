namespace Tcms.Repository.Health.Pending;

/// <summary>Plan 027 Q7's stand-in for B8's <c>ConditionDrift</c>.</summary>
internal sealed class PendingConditionDrift : IConditionDrift
{
    public Task<int> RecomputeConditionDriftAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B8");
}
