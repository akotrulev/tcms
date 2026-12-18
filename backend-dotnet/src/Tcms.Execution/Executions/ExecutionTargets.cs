using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Runs;
using Tcms.Tenancy.Persistence;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;

namespace Tcms.Execution.Executions;

/// <summary>
/// The one reading of <c>…/runs/{runId}/executions/{executionId}</c> — the Java <c>ExecutionTargets</c>. A project the caller
/// cannot see, a run that is not this project's and an execution that is not this run's are one null.
/// </summary>
internal sealed class ExecutionTargets(TcmsDbContext db, ProjectScope scope)
{
    public async Task<ExecutionTarget?> ResolveAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await db.LiveRuns(projectId).AsNoTracking().SingleOrDefaultAsync(run => run.Id == runId, cancellationToken)
                is not { } run)
        {
            return null;
        }

        var execution = await db.Set<TestExecutionRow>().SingleOrDefaultAsync(
            row => row.ProjectId == projectId && row.RunId == runId && row.Id == executionId, cancellationToken);
        return execution is null ? null : new ExecutionTarget(run, execution);
    }
}
