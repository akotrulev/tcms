using Microsoft.Extensions.DependencyInjection;
using Tcms.IntegrationTests.Harness.Clients;
using Tcms.Reporting;
using Tcms.Tenancy;
using ReportJobView = Tcms.Http.Contract.ReportJob;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Finishes a report job (plan 031 D8): runs <see cref="IReportJobRunner"/> in the project's company scope, the worker
/// being off on the test host.
/// </summary>
/// <param name="poller">A client holding <c>report:view</c> on the job's project.</param>
public sealed class ReportJobCompletion(ReportClient poller)
{
    /// <returns>The finished job, <c>COMPLETED</c> or <c>FAILED</c>, as the poll serves it.</returns>
    public async Task<ReportJobView> CompleteAsync(Guid companyId, Guid projectId, Guid jobId, CancellationToken cancellationToken)
    {
        await using var scope = SuiteSetup.Current.App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        await scope.ServiceProvider.GetRequiredService<IReportJobRunner>().RunPendingJobsAsync(cancellationToken);
        return await poller.JobAsync(projectId, jobId, cancellationToken);
    }
}
