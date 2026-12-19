namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>ExecutionFacts</c>: the two statements that read executions — the last result with <c>never_executed</c> and
/// <c>long_unexecuted</c>, and the automation-drift pair. Each owns its columns of the shared <c>case_health</c> row and no other.
/// </summary>
public interface IExecutionFacts
{
    /// <summary>Recomputes <c>never_executed</c>, <c>long_unexecuted</c> and the last result against <paramref name="cutoff"/>; the cases written.</summary>
    Task<int> RecomputeExecutionSignalsAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Recomputes <c>stale_automation</c> and <c>undeclared_automation</c> against <paramref name="cutoff"/>; the cases written.</summary>
    Task<int> RecomputeAutomationDriftAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken cancellationToken);
}
