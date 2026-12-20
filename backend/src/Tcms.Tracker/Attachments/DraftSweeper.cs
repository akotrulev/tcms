using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Tcms.Storage;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// Deletes the drafts no save claimed within <see cref="DraftLifetime"/>, at minute <see cref="Minute"/> of every hour
/// (plan 035 §2). A draft therefore lives up to an hour past its day.
/// </summary>
internal sealed partial class DraftSweeper(IDraftSweepPass pass, TimeProvider time, ILogger<DraftSweeper> logger)
    : BackgroundService
{
    public const int Minute = 7;

    public static readonly TimeSpan DraftLifetime = TimeSpan.FromHours(24);

    private PeriodicTimer? timer;

    /// <summary>The drafts to delete at <paramref name="now"/>: those uploaded more than a day before it.</summary>
    internal static Expression<Func<AttachmentRow, bool>> Expired(DateTimeOffset now)
    {
        var draft = AttachmentOwner.Draft.ColumnValue();
        var cutoff = now.UtcDateTime - DraftLifetime;
        return file => file.OwnerType == draft && file.CreatedAt < cutoff;
    }

    /// <summary>The wait until the next minute <see cref="Minute"/>, never under a second: a timer refuses no wait at all.</summary>
    internal static TimeSpan UntilNextRun(DateTimeOffset now)
    {
        var utc = now.ToUniversalTime();
        var next = new DateTimeOffset(utc.Year, utc.Month, utc.Day, utc.Hour, Minute, 0, TimeSpan.Zero);
        return next - utc < TimeSpan.FromSeconds(1) ? next.AddHours(1) - utc : next - utc;
    }

    /// <summary>The first wait starts here: since .NET 10 <see cref="BackgroundService"/> runs <c>ExecuteAsync</c> off the starting thread.</summary>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        timer = new PeriodicTimer(UntilNextRun(time.GetUtcNow()), time);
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
                ticks.Period = UntilNextRun(time.GetUtcNow());
                await RunGuardedAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            LogStopped();
        }
    }

    /// <summary>A pass that fails as a whole — the company list unreadable — costs one hour, never the loop.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The loop must outlive any one pass: a database that is down for a minute must not stop the sweep until a restart. Shutdown is rethrown first.")]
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Draft sweep failed before reaching any company; retrying at the next hour")]
    private partial void LogPassFailed(Exception failure);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Draft sweeper stopped")]
    private partial void LogStopped();
}
