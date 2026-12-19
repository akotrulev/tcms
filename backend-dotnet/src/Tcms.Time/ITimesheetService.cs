namespace Tcms.Time;

/// <summary>A timesheet period from open to decided. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface ITimesheetService
{
    Task<TimeOutcome<Tcms.Http.Contract.TimesheetPeriod>> CurrentAsync(Guid userId, DateOnly? on, CancellationToken cancellationToken);

    Task<TimeOutcome<Tcms.Http.Contract.TimesheetPeriod>> SubmitAsync(Guid userId, Guid periodId, CancellationToken cancellationToken);

    Task<TimeOutcome<Tcms.Http.Contract.TimesheetPeriod>> DecideAsync(Guid userId, Guid periodId, TimesheetDecisionBody body, CancellationToken cancellationToken);
}
