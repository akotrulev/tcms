using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Tenancy.Jobs;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>ReportJobScheduler</c>'s loop: each company's queue in a scope set to it, the only way a job row is visible.
/// One company's failure is <see cref="CompanyJobScope"/>'s to log and count; the others still run.
/// </summary>
internal sealed partial class ReportJobPass(CompanyJobScope companies, ILogger<ReportJobPass> logger) : IReportJobPass
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var jobs = 0;
        var run = await companies.ForEachCompanyAsync(
            async (company, token) => jobs += await RunCompanyAsync(company, token), cancellationToken);
        LogFinished(jobs, run.Companies, run.Failed);
    }

    /// <param name="company">A scope already set to one company.</param>
    /// <param name="cancellationToken">Stops the tick.</param>
    internal static Task<int> RunCompanyAsync(IServiceProvider company, CancellationToken cancellationToken) =>
        company.GetRequiredService<IReportJobRunner>().RunPendingJobsAsync(cancellationToken);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Report worker ran {Jobs} jobs over {Companies} companies, {Failed} of them failed")]
    private partial void LogFinished(int jobs, int companies, int failed);
}
