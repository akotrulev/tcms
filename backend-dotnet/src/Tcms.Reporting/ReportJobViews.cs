using Tcms.Http;
using Tcms.Http.Contract;
using JobRow = Tcms.Reporting.Persistence.ReportJob;

namespace Tcms.Reporting;

/// <summary>
/// What a client is told about a job — the Java <c>ReportJobView</c>, answered as the contract's <see cref="ReportJob"/> by the
/// accept, the poll and the list alike. Its URLs are composed here and never by a client.
/// </summary>
internal static class ReportJobViews
{
    /// <param name="job">The job's row.</param>
    /// <param name="sizeBytes">The stored artifact's size, or null when there is no artifact or its bytes are gone.</param>
    public static ReportJob Of(JobRow job, long? sizeBytes = null) =>
        new(
            job.ArtifactId is { } artifactId ? $"{Reports(job.ProjectId)}/artifacts/{artifactId:D}/content" : null,
            job.Error,
            job.Format,
            job.Id,
            job.ModelArtifactId is null ? null : $"{JobPath(job.ProjectId, job.Id)}/model",
            new DateTimeOffset(job.RequestedAt, TimeSpan.Zero),
            sizeBytes,
            ContractEnum.Parse<ReportJobStatus>(job.Status),
            job.Type);

    /// <summary>The poll's path: the accept's <c>Location</c>.</summary>
    public static string JobPath(Guid projectId, Guid jobId) => $"{Reports(projectId)}/jobs/{jobId:D}";

    private static string Reports(Guid projectId) => $"/api/v1/projects/{projectId:D}/reports";
}
