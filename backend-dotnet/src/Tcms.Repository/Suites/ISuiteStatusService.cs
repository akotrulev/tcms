namespace Tcms.Repository.Suites;

/// <summary>A suite's lifecycle moves. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface ISuiteStatusService
{
    Task<SuiteWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid suiteId, SuiteStatusBody? request, CancellationToken cancellationToken);
}
