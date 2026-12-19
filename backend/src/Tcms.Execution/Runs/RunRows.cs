using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Tenancy.Persistence;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Runs;

internal static class RunRows
{
    /// <summary>This project's runs that are not deleted: the second gate of a two-segment path, which RLS does not give.</summary>
    public static IQueryable<TestRunRow> LiveRuns(this TcmsDbContext db, Guid projectId) =>
        db.Set<TestRunRow>().Where(run => run.ProjectId == projectId && run.DeletedAt == null);

    /// <summary>
    /// Starts a run nobody has started, as one conditional <c>UPDATE</c>: the predicate is re-read under the row lock, so a
    /// result landing as the run is closed cannot reopen it. Never a load and save.
    /// backend/src/main/java/com/tcms/execution/TestRunRepository.java:116
    /// </summary>
    /// <returns>1 when this call started the run, 0 when it was already started, closed or not this project's.</returns>
    public static Task<int> StartIfNotStartedAsync(
        this TcmsDbContext db, Guid projectId, Guid runId, Guid? actorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var instant = now.UtcDateTime;
        return db.LiveRuns(projectId)
            .Where(run => run.Id == runId && run.Status == RunStatus.NotStarted)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(run => run.Status, RunStatus.InProgress)
                    .SetProperty(run => run.StartedAt, instant)
                    .SetProperty(run => run.UpdatedAt, instant)
                    .SetProperty(run => run.UpdatedBy, actorId),
                cancellationToken);
    }
}
