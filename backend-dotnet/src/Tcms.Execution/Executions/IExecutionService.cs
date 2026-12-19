using ExecutionView = Tcms.Http.Contract.TestExecution;

namespace Tcms.Execution.Executions;

/// <summary>Reading one execution and recording its verdict. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IExecutionService
{
    Task<ExecutionView?> FindAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, CancellationToken cancellationToken);

    Task<ExecutionWrite> RecordAsync(
        Guid userId,
        Guid projectId,
        Guid runId,
        Guid executionId,
        ExecutionResultBody body,
        long? expectedVersion,
        CancellationToken cancellationToken);
}
