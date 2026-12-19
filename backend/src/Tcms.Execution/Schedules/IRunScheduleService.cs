namespace Tcms.Execution.Schedules;

/// <summary>Creating a run schedule. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IRunScheduleService
{
    Task<RunScheduleWrite> CreateAsync(Guid userId, Guid projectId, RunScheduleBody body, CancellationToken cancellationToken);
}
