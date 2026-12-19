namespace Tcms.Execution.Runs;

/// <summary>Creating a run by hand. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IRunCreateService
{
    Task<RunWrite> CreateAsync(
        Guid userId, Guid projectId, RunWriteBody request, string? idempotencyKey, CancellationToken cancellationToken);
}
