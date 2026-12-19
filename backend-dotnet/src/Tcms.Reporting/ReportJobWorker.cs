using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Tcms.Reporting;

/// <summary>
/// Runs the pending report jobs one minute after start and then every thirty seconds — the Java <c>ReportJobScheduler</c>
/// (plan 031 D5). Nothing dispatches a job when it is requested, so the interval is the latency of a report. Registered only
/// when <c>Tcms:Reporting:Enabled</c>.
/// </summary>
/// <remarks>
/// No lease, as in the Java: the filesystem store pins a deployment to one instance. A second one could not claim the same
/// job, whose moves are conditional updates.
/// </remarks>
internal sealed partial class ReportJobWorker(IReportJobPass pass, TimeProvider time, ILogger<ReportJobWorker> logger)
    : BackgroundService
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    private PeriodicTimer? timer;

    /// <summary>The first wait starts here: since .NET 10 <see cref="BackgroundService"/> runs <c>ExecuteAsync</c> off the starting thread.</summary>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        timer = new PeriodicTimer(InitialDelay, time);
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

    /// <summary>A pass that fails as a whole — the company list unreadable — costs one interval, never the loop.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The loop must outlive any one pass: a database that is down for a minute must not end the worker until a restart. Shutdown is rethrown first.")]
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Report worker pass failed before reaching any company; retrying after the interval")]
    private partial void LogPassFailed(Exception failure);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Report worker stopped")]
    private partial void LogStopped();
}
