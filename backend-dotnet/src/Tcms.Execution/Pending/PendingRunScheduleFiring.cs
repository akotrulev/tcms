namespace Tcms.Execution.Pending;

/// <summary>Plan 028 Q5's stand-in until plan 028 B9 ports <c>RunScheduleFiringService</c>.</summary>
internal sealed class PendingRunScheduleFiring : IRunScheduleFiring
{
    public Task<IReadOnlyList<Guid>> DueAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B9");

    public Task FireAsync(Guid scheduleId, DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B9");
}
