using System.Net;
using Tcms.IntegrationTests.Harness.Clients;
using ReportJobView = Tcms.Http.Contract.ReportJob;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The requests a report endpoint test arranges with (plan 031 Q3), each asserting its own answer so that a refused
/// arrangement never reads as the refusal under test.
/// </summary>
/// <param name="world">The fixture's rows.</param>
/// <param name="lead">The Test Lead's client, which asks for completed reports and polls them.</param>
public sealed class ReportRequestFlow(ReportEndpointWorld world, ReportClient lead, CancellationToken cancellationToken)
{
    /// <summary>An accepted run summary of the project's run, asked by <paramref name="requester"/>; answers the job id.</summary>
    public async Task<Guid> RequestedAsync(ReportClient requester, Guid projectId, string format)
    {
        ArgumentNullException.ThrowIfNull(requester);
        var job = await requester.GenerateAsync(
            projectId,
            ReportBodies.Generate(ReportBodies.RunSummary, format, world.RunOf(projectId)),
            HttpStatusCode.Accepted,
            cancellationToken);
        return job.JobId;
    }

    public Task<ReportJobView> CompletedAsync(Guid projectId, Guid jobId) =>
        new ReportJobCompletion(lead).CompleteAsync(world.Acme, projectId, jobId, cancellationToken);

    /// <summary>A completed report of the project's run; answers the job id.</summary>
    public async Task<Guid> CompletedJobAsync(Guid projectId, string format)
    {
        var jobId = await RequestedAsync(lead, projectId, format);
        var job = await CompletedAsync(projectId, jobId);
        Assert.That(job.Status.ToString(), Is.EqualTo("COMPLETED"), $"report job {jobId} needs bytes; error: {job.Error}");
        return jobId;
    }

    /// <summary>A completed report of the project's run; answers the artifact id its <c>downloadUrl</c> names.</summary>
    public async Task<Guid> ArtifactAsync(Guid projectId, string format)
    {
        var jobId = await CompletedJobAsync(projectId, format);
        var job = await lead.JobAsync(projectId, jobId, cancellationToken);
        Assert.That(job.DownloadUrl, Does.EndWith("/content"), $"report job {jobId} download URL");
        return Guid.Parse(job.DownloadUrl!.Split('/')[^2]);
    }

    /// <summary>
    /// Returns with the Java worker's next tick at least 30 s away, by waiting for one tick to finish a job: a job requested
    /// now stays <c>PENDING</c> while the test looks at it. The .NET test host runs no worker.
    /// </summary>
    public async Task AwaitWorkerQuietAsync()
    {
        if (SuiteSetup.Current.App is null)
        {
            await CompletedJobAsync(world.Project, "MD");
        }
    }

    /// <summary><paramref name="owner"/>'s saved run summary called <paramref name="name"/>; answers its id.</summary>
    public async Task<Guid> SavedAsync(ReportClient owner, Guid projectId, string name)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var saved = await owner.SaveAsync(projectId, ReportBodies.Definition(name, world.Run), cancellationToken);
        return saved.Id;
    }

    /// <summary>The names in the caller's list, in the order served.</summary>
    public async Task<IReadOnlyList<string>> DefinitionNamesAsync(ReportClient caller, Guid projectId)
    {
        ArgumentNullException.ThrowIfNull(caller);
        return (await caller.DefinitionsAsync(projectId, cancellationToken)).Select(definition => definition.Name).ToList();
    }

    /// <summary>The status each of <paramref name="formats"/> is answered with when asked for by name.</summary>
    public async Task<IReadOnlyList<HttpStatusCode>> GenerateStatusesAsync(ReportClient requester, IEnumerable<string> formats)
    {
        ArgumentNullException.ThrowIfNull(requester);
        ArgumentNullException.ThrowIfNull(formats);
        var statuses = new List<HttpStatusCode>();
        foreach (var format in formats)
        {
            var response = await requester.GenerateRawAsync(
                world.Project, ReportBodies.Generate(ReportBodies.RunSummary, format, world.Run), null, cancellationToken);
            statuses.Add(response.StatusCode);
        }

        return statuses;
    }
}
