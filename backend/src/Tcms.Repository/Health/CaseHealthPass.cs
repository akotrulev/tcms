using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Tenancy.Jobs;

namespace Tcms.Repository.Health;

/// <summary>One pass of the hourly job: every company, each in its own scope. A seam so <see cref="CaseHealthJob"/>'s timing is testable without a database.</summary>
internal interface ICaseHealthPass
{
    Task RunAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The Java <c>CaseHealthScheduler.recomputeAllCompanies</c>: <see cref="CompanyJobScope.ForEachCompanyAsync"/> over <see cref="ICaseHealthRecompute"/>. The
/// per-company catch is the scope's (plan 025 D36) — a company whose recompute fails is logged and counted there, and the pass moves on.
/// </summary>
internal sealed partial class CaseHealthPass(CompanyJobScope jobs, ILogger<CaseHealthPass> logger) : ICaseHealthPass
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var run = await jobs.ForEachCompanyAsync(
            async (services, token) => await services.GetRequiredService<ICaseHealthRecompute>().RecomputeAsync(HealthTrigger.Schedule, token),
            cancellationToken);
        LogFinished(run.Companies - run.Failed, run.Failed);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Case-health recompute finished for {Done} companies, {Failed} failed")]
    private partial void LogFinished(int done, int failed);
}
