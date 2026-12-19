namespace Tcms.Time;

/// <summary>Logging time. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface ITimeEntryService
{
    Task<TimeOutcome<Tcms.Http.Contract.TimeEntry>> LogAsync(Guid userId, TimeEntryBody body, CancellationToken cancellationToken);
}
