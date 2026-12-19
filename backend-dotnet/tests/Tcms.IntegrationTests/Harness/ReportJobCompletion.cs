using Microsoft.Extensions.DependencyInjection;
using Tcms.IntegrationTests.Harness.Clients;
using Tcms.Reporting;
using Tcms.Tenancy;
using JobStatus = Tcms.Http.Contract.ReportJobStatus;
using ReportJobView = Tcms.Http.Contract.ReportJob;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Finishes a report job on either target (plan 031 D8). On .NET it runs <see cref="IReportJobRunner"/> in the project's
/// company scope, the worker being off on the test host. On Java in compose the worker is on (first tick 60 s after start,
/// then 30 s after each), so it polls the job until its status is terminal, at most 120 s.
/// </summary>
/// <param name="poller">A client holding <c>report:view</c> on the job's project.</param>
public sealed class ReportJobCompletion(ReportClient poller)
{
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(120);

    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

    /// <returns>The finished job, <c>COMPLETED</c> or <c>FAILED</c>, as the poll serves it.</returns>
    public async Task<ReportJobView> CompleteAsync(Guid companyId, Guid projectId, Guid jobId, CancellationToken cancellationToken)
    {
        if (SuiteSetup.Current.App is { } app)
        {
            await using var scope = app.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
            await scope.ServiceProvider.GetRequiredService<IReportJobRunner>().RunPendingJobsAsync(cancellationToken);
            return await poller.JobAsync(projectId, jobId, cancellationToken);
        }

        var started = TimeProvider.System.GetTimestamp();
        using var tick = new PeriodicTimer(Poll);
        var job = await poller.JobAsync(projectId, jobId, cancellationToken);
        while (job.Status is JobStatus.PENDING or JobStatus.RUNNING && TimeProvider.System.GetElapsedTime(started) < Bound)
        {
            await tick.WaitForNextTickAsync(cancellationToken);
            job = await poller.JobAsync(projectId, jobId, cancellationToken);
        }

        Assert.That(
            job.Status is JobStatus.COMPLETED or JobStatus.FAILED,
            Is.True,
            $"Report job {jobId} is still {job.Status} after {Bound.TotalSeconds} s.");
        return job;
    }
}
