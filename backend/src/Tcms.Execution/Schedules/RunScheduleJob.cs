using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tcms.Execution.Schedules;

/// <summary>
/// Fires due run schedules three minutes after start and then every minute — the Java <c>RunScheduleScheduler</c>. A minute is the
/// feature's resolution, so it is not configurable; only <c>Tcms:RunSchedule:Enabled</c> is, read when the job starts. There is no
/// lease: the slot's idempotency key and the row's <c>lock_version</c> keep two instances from making two runs.
/// </summary>
internal sealed partial class RunScheduleJob(
    IRunSchedulePass pass, IOptions<RunScheduleOptions> options, TimeProvider time, ILogger<RunScheduleJob> logger)
    : BackgroundService
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(3);

    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private PeriodicTimer? timer;

    /// <summary>The first wait starts here: since .NET 10 <see cref="BackgroundService"/> runs <c>ExecuteAsync</c> off the starting thread.</summary>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        if (options.Value.Enabled)
        {
            timer = new PeriodicTimer(InitialDelay, time);
        }
        else
        {
            LogDisabled();
        }

        return base.StartAsync(cancellationToken);
    }

    public override void Dispose()
    {
        timer?.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (timer is not { } ticks)
        {
            return;
        }

        try
        {
            while (await ticks.WaitForNextTickAsync(stoppingToken))
            {
                ticks.Period = Interval;
                await RunGuardedAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            LogStopped();
        }
    }

    /// <summary>A pass that fails as a whole — the company list unreadable — costs one minute, never the loop.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The loop must outlive any one pass: a database that is down for a minute must not end the schedules until a restart. Shutdown is rethrown first.")]
    internal async Task RunGuardedAsync(CancellationToken stoppingToken)
    {
        try
        {
            await pass.RunAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            LogPassFailed(failure);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Run schedules are not fired by this instance (Tcms:RunSchedule:Enabled is false)")]
    private partial void LogDisabled();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Run-schedule pass failed before reaching any company; retrying after the interval")]
    private partial void LogPassFailed(Exception failure);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Run-schedule job stopped")]
    private partial void LogStopped();
}
