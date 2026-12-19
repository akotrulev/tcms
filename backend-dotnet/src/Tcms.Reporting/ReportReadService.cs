using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;
using ArtifactRow = Tcms.Reporting.Persistence.ReportArtifact;
using JobRow = Tcms.Reporting.Persistence.ReportJob;

namespace Tcms.Reporting;

/// <summary>
/// What a project has asked for, where one job got to, what this server renders and the bytes a job wrote — the Java
/// <c>ReportReadService</c>. Reading costs <c>report:view</c>; taking the file away costs <c>report:export</c>.
/// </summary>
/// <remarks>
/// No job or artifact is resolved by id alone: the gate is over the project in the path, so every lookup is scoped by it too.
/// </remarks>
internal sealed partial class ReportReadService(
    TcmsDbContext db,
    ProjectScope scope,
    ReportRenderers renderers,
    ReportComputations computations,
    IReportStore store,
    ILogger<ReportReadService> logger) : IReportReadService
{
    // The operation declares no paging, so the bound is its own.
    private const int ListedJobs = 100;

    /// <summary>A <c>FAILED</c> job is found, with its <c>error</c>: the look succeeded, the report did not.</summary>
    public Task<ReportRead<ReportJob>> PollAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        GatedAsync(userId, projectId, ReportPermissions.View, async () =>
        {
            var job = await db.Set<JobRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == jobId && row.ProjectId == projectId, cancellationToken);
            if (job is null)
            {
                return null;
            }

            var sizes = await SizesOfAsync([job], cancellationToken);
            return ReportJobViews.Of(job, sizes.GetValueOrDefault(job.Id));
        }, cancellationToken);

    /// <summary>The project's jobs, whoever asked for them, newest first.</summary>
    public Task<ReportRead<IReadOnlyList<ReportJob>>> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        GatedAsync<IReadOnlyList<ReportJob>>(userId, projectId, ReportPermissions.View, async () =>
        {
            var jobs = await db.Set<JobRow>().AsNoTracking()
                .Where(row => row.ProjectId == projectId)
                .OrderByDescending(row => row.RequestedAt)
                .ThenByDescending(row => row.Id)
                .Take(ListedJobs)
                .ToListAsync(cancellationToken);
            var sizes = await SizesOfAsync(jobs, cancellationToken);
            return [.. jobs.Select(job => ReportJobViews.Of(job, sizes.GetValueOrDefault(job.Id)))];
        }, cancellationToken);

    /// <summary>
    /// The same answer for every project, gated all the same: which renderers are installed is not for a stranger.
    /// </summary>
    public Task<ReportRead<ReportCapabilities>> CapabilitiesAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        GatedAsync(
            userId,
            projectId,
            ReportPermissions.View,
            () => Task.FromResult<ReportCapabilities?>(ReportCapabilitiesView.Of(renderers.Supported, computations.Supported)),
            cancellationToken);

    /// <summary>The JSON model of a job, for reading on screen. A job with none is not found, and offers no <c>modelUrl</c>.</summary>
    public Task<ReportRead<ReportDownload>> OpenModelAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        GatedAsync(userId, projectId, ReportPermissions.View, async () =>
        {
            var modelId = await db.Set<JobRow>().AsNoTracking()
                .Where(row => row.Id == jobId && row.ProjectId == projectId)
                .Select(row => row.ModelArtifactId)
                .SingleOrDefaultAsync(cancellationToken);
            return modelId is { } artifactId ? await OpenAsync(projectId, artifactId, cancellationToken) : null;
        }, cancellationToken);

    public Task<ReportRead<ReportDownload>> OpenArtifactAsync(
        Guid userId, Guid projectId, Guid artifactId, CancellationToken cancellationToken) =>
        GatedAsync(
            userId,
            projectId,
            ReportPermissions.Export,
            () => OpenAsync(projectId, artifactId, cancellationToken),
            cancellationToken);

    // Unreachable and "names nothing here" are one NotFound, so the difference tells a caller nothing about a project.
    private async Task<ReportRead<T>> GatedAsync<T>(
        Guid userId, Guid projectId, string permission, Func<Task<T?>> read, CancellationToken cancellationToken)
        where T : class =>
        await scope.GateAsync(userId, projectId, permission, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await read() is { } value ? new ReportRead<T>.Found(value) : new ReportRead<T>.NotFound(),
            ProjectScope.Gate.Denied => new ReportRead<T>.Forbidden(),
            _ => new ReportRead<T>.NotFound(),
        };

    // One query for the page, then one stat per artifact. Bytes that have gone read as "size unknown", not as a failed list.
    private async Task<Dictionary<Guid, long?>> SizesOfAsync(IReadOnlyList<JobRow> jobs, CancellationToken cancellationToken)
    {
        var artifactIds = jobs.Select(job => job.ArtifactId).OfType<Guid>().ToList();
        if (artifactIds.Count == 0)
        {
            return [];
        }

        var keys = await db.Set<ArtifactRow>().AsNoTracking()
            .Where(artifact => artifactIds.Contains(artifact.Id))
            .ToDictionaryAsync(artifact => artifact.Id, artifact => artifact.StorageKey, cancellationToken);
        return jobs.ToDictionary(
            job => job.Id,
            job => job.ArtifactId is { } id && keys.TryGetValue(id, out var key) ? store.Size(key) : null);
    }

    /// <summary>
    /// The artifact, if a job of this project wrote it in either slot: <c>report_artifact</c> has no <c>project_id</c>. The
    /// job also names the report, which is what the file is called after.
    /// </summary>
    private async Task<ReportDownload?> OpenAsync(Guid projectId, Guid artifactId, CancellationToken cancellationToken)
    {
        var reportType = await db.Set<JobRow>().AsNoTracking()
            .Where(job => job.ProjectId == projectId && (job.ArtifactId == artifactId || job.ModelArtifactId == artifactId))
            .Select(job => job.Type)
            .FirstOrDefaultAsync(cancellationToken);
        if (reportType is null
            || await db.Set<ArtifactRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == artifactId, cancellationToken) is not { } artifact)
        {
            return null;
        }

        if (store.Open(artifact.StorageKey) is not { } blob)
        {
            // The bytes are written before the row, so this is a store that lost a file.
            LogBytesMissing(artifactId);
            return null;
        }

        // A format this server no longer renders is still downloadable, as bytes.
        var renderer = renderers.Find(Enum.Parse<ReportFormat>(artifact.Format));
        var extension = renderer?.FileExtension ?? artifact.Format.ToLowerInvariant();
        return new ReportDownload(
            $"{reportType}-{artifactId:D}.{extension}", renderer?.ContentType ?? "application/octet-stream", blob);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Report artifact {ArtifactId} has a row and no bytes in the report store")]
    private partial void LogBytesMissing(Guid artifactId);
}
