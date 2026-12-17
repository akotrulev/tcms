using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Tcms.Auth;

/// <summary>
/// Runs <see cref="ISsoLoginAttemptPurge"/> hourly, the first time four minutes after start — the Java schedule
/// (<c>initialDelay = PT4M</c>, <c>fixedDelay = PT1H</c>), off the outbox's minute so the two never start together.
/// Delays are read from <see cref="TimeProvider"/>, so a test host's fake clock never fires it.
/// </summary>
internal sealed partial class SsoLoginAttemptPurgeService(
    ISsoLoginAttemptPurge purge, TimeProvider time, ILogger<SsoLoginAttemptPurgeService> logger) : BackgroundService
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(4);

    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, time, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunGuardedAsync(stoppingToken);
                await Task.Delay(Interval, time, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            LogStopped(logger);
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The loop must outlive any one run: a database down for a minute must not stop the purge until a restart. Shutdown is rethrown first.")]
    internal async Task RunGuardedAsync(CancellationToken stoppingToken)
    {
        try
        {
            var deleted = await purge.PurgeExpiredAsync(stoppingToken);
            LogPurged(logger, deleted);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            LogFailed(logger, failure);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged {Deleted} expired sign-in attempts")]
    private static partial void LogPurged(ILogger logger, int deleted);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in attempt purge failed; retrying after the interval")]
    private static partial void LogFailed(ILogger logger, Exception failure);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sign-in attempt purge stopped")]
    private static partial void LogStopped(ILogger logger);
}
