using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Tcms.Tracker.Imports;

/// <summary>
/// Sweeps for stranded runs two minutes after start and then every five — the Java <c>ImportReaper</c>'s schedule. It is the
/// latency of nothing: <c>Tcms:Tracker:Imports:RunTimeout</c> decides how long somebody waits.
/// </summary>
internal sealed partial class ImportReaperJob(IImportReapPass pass, TimeProvider time, ILogger<ImportReaperJob> logger)
    : BackgroundService
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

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
        Justification = "The loop must outlive any one pass: a database that is down for a minute must not leave stranded runs until a restart. Shutdown is rethrown first.")]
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Import reaper pass failed before reaching any company; retrying after the interval")]
    private partial void LogPassFailed(Exception failure);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Import reaper stopped")]
    private partial void LogStopped();
}
