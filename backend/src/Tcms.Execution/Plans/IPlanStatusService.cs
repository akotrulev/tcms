namespace Tcms.Execution.Plans;

/// <summary>A plan's lifecycle moves. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IPlanStatusService
{
    Task<PlanWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid planId, PlanStatusBody request, CancellationToken cancellationToken);
}
