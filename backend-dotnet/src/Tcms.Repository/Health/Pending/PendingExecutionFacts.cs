namespace Tcms.Repository.Health.Pending;

/// <summary>Plan 027 Q7's stand-in for B8's <c>ExecutionFacts</c>.</summary>
internal sealed class PendingExecutionFacts : IExecutionFacts
{
    public Task<int> RecomputeExecutionSignalsAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B8");

    public Task<int> RecomputeAutomationDriftAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B8");
}
