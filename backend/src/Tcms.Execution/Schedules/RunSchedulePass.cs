using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Tenancy;
using Tcms.Tenancy.Jobs;

namespace Tcms.Execution.Schedules;

/// <summary>
/// The Java <c>RunScheduleScheduler</c>'s loop. <c>run_schedule</c> is under <c>FORCE ROW LEVEL SECURITY</c>, so the due read is
/// asked one company at a time, and each fire gets its own scope: one that fails costs neither the schedules fired before it nor
/// the ones after it. Every company's sweep is stamped from one instant.
/// </summary>
internal sealed partial class RunSchedulePass(
    CompanyJobScope companies, ChildScopes scopes, TimeProvider time, ILogger<RunSchedulePass> logger) : IRunSchedulePass
{
    public Task RunAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return companies.ForEachCompanyAsync((company, stopping) => FireDueAsync(company, now, stopping), cancellationToken);
    }

    /// <param name="company">A scope already set to one company.</param>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "One schedule's failure must not cost the company's other schedules their slot; it is logged with both ids and stays due for the next tick. Shutdown is rethrown first.")]
    internal async Task FireDueAsync(IServiceProvider company, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var companyId = company.GetRequiredService<ICompanyContext>().CompanyId ?? throw new CompanyContextMissingException();
        foreach (var scheduleId in await company.GetRequiredService<IRunScheduleFiring>().DueAsync(now, cancellationToken))
        {
            try
            {
                await scopes.InCompanyAsync(companyId, async services =>
                {
                    await services.GetRequiredService<IRunScheduleFiring>().FireAsync(scheduleId, now, cancellationToken);
                    return scheduleId;
                });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception failure)
            {
                LogFireFailed(failure, companyId, scheduleId);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Firing run schedule {ScheduleId} of company {CompanyId} failed; it stays due")]
    private partial void LogFireFailed(Exception failure, Guid companyId, Guid scheduleId);
}
