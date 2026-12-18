namespace Tcms.Execution;

/// <summary>
/// The poller's two steps for one company — the Java <c>RunScheduleRepository.findDue</c> and
/// <c>RunScheduleFiringService.fire</c>. Declared in plan 028 Q5 so the firing tests could be written before the code; plan 028 B9
/// implements it.
/// </summary>
/// <remarks>
/// The caller has set the company and opened no transaction: each call is its own unit of work, and joins a caller's when there
/// is one, so that one schedule's failure never rolls back the schedules fired before it.
/// </remarks>
public interface IRunScheduleFiring
{
    /// <summary>The ids of the company's enabled schedules whose next fire time is not after <paramref name="now"/>.</summary>
    Task<IReadOnlyList<Guid>> DueAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Fires the schedule if it is still due at <paramref name="now"/>, reading the row inside its own unit of work. A refusal is
    /// recorded on the schedule, never thrown, and the next fire time advances either way. An unknown id does nothing.
    /// </summary>
    Task FireAsync(Guid scheduleId, DateTimeOffset now, CancellationToken cancellationToken);
}
