using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Tcms.Repository.Health;

/// <summary>
/// Recomputes every company's case health two minutes after start and then every hour — the Java <c>CaseHealthScheduler</c>
/// (<c>@Scheduled(initialDelay = PT2M, fixedDelay = PT1H)</c>). Registered only when <c>Tcms:CaseHealth:Enabled</c> (plan 027 D6). Waits run on the injected
/// <see cref="TimeProvider"/>, so a test host's fake clock never fires it unless the test advances it.
/// </summary>
/// <remarks>
/// The period is the hour from the first tick on (the Java's was an hour after each pass ended), set before the pass runs so the schedule never depends on how long
/// a pass took. A tick that falls while a pass is still running is dropped, not queued: a recompute that outlasts its interval does not pile up. Nothing is kept between
/// passes; the work is idempotent (an upsert), so a second instance running the same pass only repeats it.
/// </remarks>
internal sealed partial class CaseHealthJob(ICaseHealthPass pass, TimeProvider time, ILogger<CaseHealthJob> logger) : BackgroundService
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private PeriodicTimer? timer;

    /// <summary>
    /// The first interval starts here, not when the loop first runs: since .NET 10 <see cref="BackgroundService"/> runs <c>ExecuteAsync</c> off the starting thread, so
    /// "two minutes after start" would otherwise start whenever that thread got going.
    /// </summary>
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
        var ticks = timer ?? throw new InvalidOperationException("The job's loop was started without StartAsync.");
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
        Justification = "The loop must outlive any one pass: a database that is down for a minute must not end the recompute until a restart. Shutdown is rethrown first; per-company failures never reach here.")]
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Case-health pass failed before reaching any company; retrying after the interval")]
    private partial void LogPassFailed(Exception failure);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Case-health job stopped")]
    private partial void LogStopped();
}
