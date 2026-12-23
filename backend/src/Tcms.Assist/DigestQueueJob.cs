using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tcms.Assist;

/// <summary>
/// Runs <see cref="IDigestQueue"/> once a day at <see cref="DigestOptions.DigestHourUtc"/>. Every host runs it: the pass
/// holds a lock per company and skips a project already queued since the hour, so a second host or a restart queues
/// nothing twice. A host that is down at the hour queues nothing until the next one.
/// </summary>
internal sealed partial class DigestQueueJob(
    IDigestQueue queue, IOptions<DigestOptions> options, TimeProvider time, ILogger<DigestQueueJob> logger) : BackgroundService
{
    /// <summary>A timer can fire a moment early; the wait left is then raised to this, the shortest it takes.</summary>
    private static readonly TimeSpan ShortestWait = TimeSpan.FromSeconds(1);

    private PeriodicTimer? timer;

    /// <summary>The first wait starts here, because <c>ExecuteAsync</c> runs off the starting thread.</summary>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        timer = new PeriodicTimer(UntilNextHour(), time);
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
                ticks.Period = UntilNextHour();
                await RunGuardedAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            LogStopped();
        }
    }

    private TimeSpan UntilNextHour()
    {
        var now = time.GetUtcNow();
        var wait = options.Value.NextHourAfter(now) - now;
        return wait > ShortestWait ? wait : ShortestWait;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The loop must outlive any one pass: a database that is down at one digest hour must not end the next day's. Shutdown is rethrown first; per-company failures never reach here.")]
    private async Task RunGuardedAsync(CancellationToken stoppingToken)
    {
        try
        {
            await queue.RunAsync(stoppingToken);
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "The daily digest queue failed before reaching any company; the next digest hour tries again")]
    private partial void LogPassFailed(Exception failure);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The daily digest queue job stopped")]
    private partial void LogStopped();
}
