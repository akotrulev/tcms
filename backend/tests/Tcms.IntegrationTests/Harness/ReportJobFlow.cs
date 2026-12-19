using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Reporting;
using Tcms.Storage;
using Tcms.Tenancy;
using ReportJobView = Tcms.Http.Contract.ReportJob;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Drives the report pipeline with no HTTP in the way (plan 031 Q3), as the Java <c>ReportJobPipelineTest</c> did: each call
/// is one DI scope of the host set to one company, with no transaction of this flow's, because the unit of work is the
/// service's own.
/// </summary>
public sealed class ReportJobFlow(TcmsAppFactory host, Seed seed, ReportJobPipelineWorld world, CancellationToken cancellationToken)
{
    /// <summary>
    /// A request for <paramref name="type"/> by <paramref name="userId"/>. With no <paramref name="parameters"/> it names the
    /// project's run.
    /// </summary>
    public Task<ReportJobRequest> RequestAsync(Guid userId, Guid projectId, string type, string format, string? parameters = null) =>
        InAsync<IReportJobService, ReportJobRequest>(
            world.ProjectOf(projectId).Company,
            service => service.RequestAsync(
                userId,
                projectId,
                definitionId: null,
                type,
                format,
                parameters ?? $$"""{"runId":"{{world.RunOf(projectId)}}"}""",
                idempotencyKey: null,
                cancellationToken));

    /// <summary>A request that must be accepted; answers the job id the client would poll.</summary>
    public async Task<Guid> AcceptedAsync(Guid userId, Guid projectId, string type, string format, string? parameters = null)
    {
        var outcome = await RequestAsync(userId, projectId, type, format, parameters);
        Assert.That(outcome, Is.InstanceOf<ReportJobRequest.Accepted>(), $"request for {type} {format}");
        return ((ReportJobRequest.Accepted)outcome).Job.JobId;
    }

    public Task<int> RunWorkerAsync(Guid companyId) =>
        InAsync<IReportJobRunner, int>(companyId, runner => runner.RunPendingJobsAsync(cancellationToken));

    /// <summary>A tick from a scope whose company nobody set.</summary>
    public async Task<int> RunWorkerWithNoCompanyAsync()
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IReportJobRunner>().RunPendingJobsAsync(cancellationToken);
    }

    /// <summary>Leaves the job as a worker that died <paramref name="age"/> ago on the host's clock would: claimed and unfinished.</summary>
    public async Task AbandonAsync(Guid companyId, Guid jobId, TimeSpan age)
    {
        var written = await seed.ReportJobClaimedAsync(companyId, jobId, host.Time.GetUtcNow() - age, cancellationToken);
        Assert.That(written, Is.EqualTo(1), $"the claim of job {jobId}");
    }

    /// <summary>Acme's job as the Acme lead's poll serves it; it must be found.</summary>
    public async Task<ReportJobView> PollAsync(Guid jobId)
    {
        var outcome = await InAsync<IReportReadService, ReportRead<ReportJobView>>(
            world.Acme.Company,
            service => service.PollAsync(world.Lead, world.Acme.Project, jobId, cancellationToken));
        Assert.That(outcome, Is.InstanceOf<ReportRead<ReportJobView>.Found>(), $"poll of job {jobId}");
        return ((ReportRead<ReportJobView>.Found)outcome).Value;
    }

    /// <summary>
    /// The bytes under <paramref name="storageKey"/> as the download would serve them, straight out of the store. They must be
    /// there, and as long as the store says.
    /// </summary>
    public async Task<string> ReadTextAsync(string storageKey)
    {
        await using var blob = host.Services.GetRequiredService<IReportStore>().Open(storageKey);
        Assert.That(blob, Is.Not.Null, $"bytes under {storageKey}");
        using var copy = new MemoryStream();
        await blob!.Content.CopyToAsync(copy, cancellationToken);
        Assert.That(copy.Length, Is.EqualTo(blob.Size), $"length of {storageKey}");
        return Encoding.UTF8.GetString(copy.ToArray());
    }

    private async Task<TResult> InAsync<TService, TResult>(Guid companyId, Func<TService, Task<TResult>> call)
        where TService : notnull
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
