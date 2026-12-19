namespace Tcms.Execution.Plans;

/// <summary>Creating a test plan. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IPlanCreateService
{
    Task<PlanWrite> CreateAsync(
        Guid userId, Guid projectId, PlanWriteBody request, string? idempotencyKey, CancellationToken cancellationToken);
}
