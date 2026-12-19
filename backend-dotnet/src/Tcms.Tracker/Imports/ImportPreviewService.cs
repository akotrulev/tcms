using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;
using SourceProjectView = Tcms.Http.Contract.SourceProject;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The dry run — the Java <c>ImportPreviewService</c>. Nothing here writes. The gate, then the read of the source with no
/// transaction and no connection held, then a few reads of this project's own workflow and keys.
/// </summary>
internal sealed partial class ImportPreviewService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    ImportSources sources,
    IOptions<ImportSettings> settings,
    ICompanyContext companyContext,
    ILogger<ImportPreviewService> logger)
{
    private const string Import = "issue:import";

    private const string NotFound = "That project was not found, or this account cannot read it.";

    /// <summary>
    /// The projects one credential can see. The request names no project of ours, so the gate is holding
    /// <c>issue:import</c> on any visible one; there is nothing whose existence a 404 would hide.
    /// </summary>
    public async Task<TrackerGate<ImportRead<SourceProjectList>>> SourceProjectsAsync(
        Guid userId, ImportConnectionBody body, CancellationToken cancellationToken)
    {
        if (!await MayImportSomewhereAsync(userId, cancellationToken))
        {
            return new TrackerGate<ImportRead<SourceProjectList>>.Denied();
        }

        if (body.Read() is not { } connection)
        {
            return new TrackerGate<ImportRead<SourceProjectList>>.Allowed(
                new ImportRead<SourceProjectList>.Invalid(ImportConnectionBody.Errors));
        }

        var found = await sources.CallAsync(
            connection, source => source.ProjectsAsync(connection, cancellationToken), cancellationToken);
        return new TrackerGate<ImportRead<SourceProjectList>>.Allowed(new ImportRead<SourceProjectList>.Answered(
            new SourceProjectList(
                [.. found.Select(project => new SourceProjectView(project.IssueCount, project.Key, project.Name))])));
    }

    /// <summary>What the import would do to the named project, computed and written nowhere.</summary>
    public async Task<TrackerGate<ImportRead<ImportPreview>>> PreviewAsync(
        Guid userId, ImportPreviewBody body, CancellationToken cancellationToken)
    {
        if (body.ProjectId is not { } projectId)
        {
            return new TrackerGate<ImportRead<ImportPreview>>.Allowed(new ImportRead<ImportPreview>.Invalid(
                FieldErrors.One("projectId", "Name the project to import into.")));
        }

        return await scope.GatedAsync<ImportRead<ImportPreview>>(
            userId,
            projectId,
            Import,
            async project =>
            {
                if (body.Connection?.Read() is not { } connection)
                {
                    return new ImportRead<ImportPreview>.Invalid(ImportConnectionBody.Errors);
                }

                if (string.IsNullOrWhiteSpace(body.SourceProjectKey))
                {
                    return new ImportRead<ImportPreview>.Invalid(
                        FieldErrors.One("sourceProjectKey", "Name the project to import from."));
                }

                return new ImportRead<ImportPreview>.Answered(
                    await TracedAsync(userId, project, connection, body.SourceProjectKey, cancellationToken));
            },
            cancellationToken);
    }

    /// <summary>
    /// The span keeps the outcome and not the two source exceptions themselves: their messages and causes name the source's
    /// host, which goes into no attribute.
    /// </summary>
    private async Task<ImportPreview> TracedAsync(
        Guid userId, ProjectEntity project, ImportConnection connection, string key, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ImportPreviewSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TelemetryAttributes.ProjectId, project.Id);
        activity?.SetTag(TrackerTelemetry.ProviderTag, TrackerTelemetry.ProviderName(connection.Provider));
        try
        {
            var preview = await ReadAsync(project, connection, key, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, preview.Blockers.Count == 0 ? "ok" : "blocked");
            LogPreviewed(project.Id, preview.Totals.Issues, preview.Blockers.Count);
            return preview;
        }
        catch (Exception refused) when (refused is ImportUrlRefusedException or ImportSourceUnavailableException)
        {
            activity?.SetTag(TelemetryAttributes.Outcome, refused is ImportUrlRefusedException ? "refused" : "unavailable");
            activity?.SetStatus(ActivityStatusCode.Error, refused.GetType().Name);
            throw;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<ImportPreview> ReadAsync(
        ProjectEntity project, ImportConnection connection, string key, CancellationToken cancellationToken)
    {
        var maxIssues = settings.Value.MaxIssues;
        var sourceIssues = await IssueCountAsync(connection, key, cancellationToken);
        if (sourceIssues > maxIssues)
        {
            return OverCap(project, key, sourceIssues, maxIssues);
        }

        var snapshot = await sources.CallAsync(
            connection,
            source => source.SnapshotAsync(connection, key, static _ => { }, cancellationToken),
            cancellationToken);
        return await AssembleAsync(project, connection, key, snapshot, cancellationToken);
    }

    /// <summary>The source's own count, asked before a project that cannot be imported is read whole.</summary>
    /// <exception cref="ImportSourceUnavailableException">The credential cannot see the project: one state for every
    /// source-side failure, so this is no oracle for what exists in the source.</exception>
    private async Task<int> IssueCountAsync(ImportConnection connection, string key, CancellationToken cancellationToken)
    {
        var projects = await sources.CallAsync(
            connection, source => source.ProjectsAsync(connection, cancellationToken), cancellationToken);
        return projects.FirstOrDefault(found => string.Equals(found.Key, key, StringComparison.OrdinalIgnoreCase))?.IssueCount
            ?? throw new ImportSourceUnavailableException(NotFound);
    }

    /// <summary>An over-large source is a preview with one blocker, not an error the connect step would render as a fault.</summary>
    private static ImportPreview OverCap(ProjectEntity project, string key, int found, int maxIssues) =>
        new(
            blockers: [ImportPreviewRules.TooManyIssues(found, maxIssues)],
            droppedFields: [],
            projectId: project.Id,
            projectKeyPrefix: project.Key,
            sourceKeyPrefix: key,
            sourceProjectKey: key,
            statuses: [],
            totals: new ImportPreviewTotals(0, 0, 0, found, 0, 0),
            types: []);

    private async Task<ImportPreview> AssembleAsync(
        ProjectEntity project,
        ImportConnection connection,
        string key,
        SourceProjectSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var types = await db.Set<IssueType>().AsNoTracking()
            .Where(type => type.ProjectId == project.Id)
            .OrderBy(type => type.Position).ThenBy(type => type.Id)
            .ToListAsync(cancellationToken);
        var statuses = await db.Set<IssueStatus>().AsNoTracking()
            .Where(status => status.ProjectId == project.Id)
            .OrderBy(status => status.Position).ThenBy(status => status.Id)
            .ToListAsync(cancellationToken);
        var keys = snapshot.Issues.Select(issue => issue.Key).ToList();
        // Company-wide and counting soft-deleted issues, which still own their key.
        var colliding = keys.Count == 0 ? [] : await db.ExistingKeysAsync(keys, cancellationToken);
        var alreadyImported = await db.AlreadyImportedAsync(project.Id, connection, key, cancellationToken);

        return new ImportPreview(
            blockers: ImportPreviewRules.Blockers(snapshot.Issues.Count, settings.Value.MaxIssues, colliding, alreadyImported),
            droppedFields: DroppedFields.Of(snapshot, labelPerSprint: false),
            projectId: project.Id,
            projectKeyPrefix: project.Key,
            sourceKeyPrefix: ImportPreviewRules.KeyPrefix(snapshot, key),
            sourceProjectKey: key,
            statuses: [.. snapshot.Statuses.Select(status => ImportPreviewRules.StatusRow(status, statuses))],
            totals: ImportPreviewRules.Totals(snapshot),
            types: [.. snapshot.Types.Select(type => ImportPreviewRules.TypeRow(type, types))]);
    }

    private async Task<bool> MayImportSomewhereAsync(Guid userId, CancellationToken cancellationToken)
    {
        foreach (var project in await scope.AllVisibleAsync(userId, cancellationToken))
        {
            if (await access.CanDoAsync(userId, project.Id, Import, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Import preview for project {ProjectId}: {Issues} issues, {Blockers} blockers")]
    private partial void LogPreviewed(Guid projectId, int issues, int blockers);
}
