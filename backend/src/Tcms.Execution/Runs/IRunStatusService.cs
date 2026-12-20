namespace Tcms.Execution.Runs;

/// <summary>Closing or reopening a run. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IRunStatusService
{
    Task<RunWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid runId, RunStatusBody request, CancellationToken cancellationToken);
}
