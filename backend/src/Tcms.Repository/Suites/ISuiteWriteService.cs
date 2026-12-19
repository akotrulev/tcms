namespace Tcms.Repository.Suites;

/// <summary>Creating a suite. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface ISuiteWriteService
{
    Task<SuiteWrite> CreateAsync(
        Guid userId, Guid projectId, SuiteBody request, string? idempotencyKey, CancellationToken cancellationToken);
}
