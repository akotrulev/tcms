namespace Tcms.Repository.Health;

/// <summary>The Java <c>ConditionDrift</c>: <c>condition_drift</c>, the newest version snapshot against the live condition library.</summary>
public interface IConditionDrift
{
    Task<int> RecomputeConditionDriftAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
