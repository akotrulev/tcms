using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Tenancy.Jobs;

namespace Tcms.Tenancy;

/// <summary>
/// Runs <see cref="OutboxDispatcher"/> for every company, every <see cref="OutboxOptions.Interval"/> after a minute's
/// grace — the Java <c>OutboxScheduler</c>. The company loop and its per-company isolation are
/// <see cref="CompanyJobScope"/>'s; this class only times it.
/// </summary>
/// <remarks>
/// <para>A fixed delay after each run, not a wall-clock schedule, so it never lands on the same tick as every other
/// job; the initial delay keeps it off the start-up path. Waits run on the injected <see cref="TimeProvider"/>, so a
/// test host's fake clock never fires it unless the test advances it.</para>
/// <para>One process per deployment (the self-hosted shape): overlapping runs stay safe anyway, because a row is
/// claimed under a row lock and a lease, so a second worker finds it leased.</para>
/// </remarks>
public sealed partial class OutboxDispatcherService(
    CompanyJobScope jobs, IOptions<OutboxOptions> options, TimeProvider time, ILogger<OutboxDispatcherService> logger)
    : BackgroundService
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(1);

    /// <summary>One pass over every company; what it did.</summary>
    public async Task<OutboxRun> RunOnceAsync(CancellationToken cancellationToken)
    {
        var delivered = 0;
        var run = await jobs.ForEachCompanyAsync(
            async (services, token) => delivered += await services.GetRequiredService<OutboxDispatcher>().DispatchDueAsync(token),
            cancellationToken);
        var result = new OutboxRun(run.Companies, run.Failed, delivered);
        LogRun(result.Companies, result.FailedCompanies, result.Delivered);
        return result;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            LogDisabled();
            return;
        }

        try
        {
            await Task.Delay(InitialDelay, time, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunGuardedAsync(stoppingToken);
                await Task.Delay(settings.Interval, time, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            LogStopped();
        }
    }

    /// <summary>A run that fails as a whole — the company list unreadable — costs one interval, never the loop.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The loop must outlive any one run: a database that is down for a minute must not end delivery until a restart. Shutdown is rethrown first; per-company failures never reach here.")]
    internal async Task RunGuardedAsync(CancellationToken stoppingToken)
    {
        try
        {
            await RunOnceAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            LogRunFailed(failure);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Outbox run: {Companies} companies, {FailedCompanies} failed, {Delivered} events delivered")]
    private partial void LogRun(int companies, int failedCompanies, int delivered);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox run failed before reaching any company; retrying after the interval")]
    private partial void LogRunFailed(Exception failure);

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox dispatch is disabled (Tcms:Outbox:Enabled = false)")]
    private partial void LogDisabled();

    [LoggerMessage(Level = LogLevel.Debug, Message = "Outbox dispatch stopped")]
    private partial void LogStopped();
}
