namespace Tcms.Execution.Schedules;

/// <summary>One poll of every company's due schedules — what <see cref="RunScheduleJob"/> runs on each tick, and what its test fakes.</summary>
internal interface IRunSchedulePass
{
    Task RunAsync(CancellationToken cancellationToken);
}
