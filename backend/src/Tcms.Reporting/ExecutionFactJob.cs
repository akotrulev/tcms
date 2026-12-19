using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Tcms.Reporting;

/// <summary>
/// Refreshes the fact log and the rollups three minutes after start and then every fifteen — the Java
/// <c>ExecutionFactScheduler</c> (plan 031 D5). Registered only when <c>Tcms:Reporting:Enabled</c>. There is no lease: both
/// refreshes are idempotent upserts, so two instances write the same rows.
/// </summary>
internal sealed partial class ExecutionFactJob(IExecutionFactPass pass, TimeProvider time, ILogger<ExecutionFactJob> logger)
    : BackgroundService
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(3);

    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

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
        Justification = "The loop must outlive any one pass: a database that is down for a minute must not end the refresh until a restart. Shutdown is rethrown first.")]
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Execution-fact pass failed before reaching any company; retrying after the interval")]
    private partial void LogPassFailed(Exception failure);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Execution-fact job stopped")]
    private partial void LogStopped();
}
