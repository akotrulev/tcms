using Tcms.Http.Contract;

namespace Tcms.Execution.Runs;

/// <summary>A run and its checklist. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IRunService
{
    Task<TestRunDetail?> FindOneAsync(Guid userId, Guid projectId, Guid runId, CancellationToken cancellationToken);
}
