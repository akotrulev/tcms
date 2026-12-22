using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The smoke test of a release in production and its files (plan 043). Recording costs <c>project:contribute</c> and a
/// signed-in person, the history <c>project:contribute</c>, a file no more than reading the project.
/// </summary>
/// <remarks>A smoke test is added and never changed; recording locks the release row, so two people take turns.</remarks>
internal sealed partial class SmokeTestService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    ReleaseStepGate gate,
    IssueFiles files,
    CheckFiles checkFiles,
    ReleaseCheckViews checkViews,
    IAttachmentStore store,
    TrackerAudit audit,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<SmokeTestService> logger)
{
    private const string Contribute = "project:contribute";
    private const string Manage = "project:settings";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<ReleaseStepOutcome>> RecordAsync(
        Guid userId, Guid releaseId, SmokeTestBody? body, CancellationToken cancellationToken) =>
        gate.PersonAsync(
            userId, releaseId,
            (project, _) => SmokeTestRules.TryRead(body, out var smoke, out var refused)
                ? TracedAsync(userId, project, releaseId, smoke, body?.Replaces, cancellationToken)
                : Task.FromResult<ReleaseStepOutcome>(new ReleaseStepOutcome.Invalid(refused)),
            cancellationToken);

    /// <summary>A release in any state; newest first, those from before a mark was undone included.</summary>
    public Task<TrackerGate<ReleaseStepOutcome>> ListAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        gate.ContributorAsync(
            userId, releaseId,
            async (_, release) => new ReleaseStepOutcome.Listed(await checkViews.SmokeTestsAsync(
                release.Id, await db.SmokeTestsOf(release.Id).ToListAsync(cancellationToken), cancellationToken)),
            cancellationToken);

    /// <summary>Null for a release the caller cannot see, an id that is no file of the smoke test, and bytes that are gone.</summary>
    public async Task<IssueFileDownload?> OpenFileAsync(
        Guid userId, Guid releaseId, Guid checkId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await VisibleReleaseAsync(userId, releaseId, cancellationToken) is null)
        {
            return null;
        }

        var file = await checkFiles.OfSmokeTest(releaseId, checkId).AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken);
        return file is not null && store.Open(file.StorageKey) is { } blob
            ? new IssueFileDownload(file.Filename, file.ContentType, blob)
            : null;
    }

    public async Task<FileRemoval> RemoveFileAsync(
        Guid userId, Guid releaseId, Guid checkId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await VisibleReleaseAsync(userId, releaseId, cancellationToken) is not { } release)
        {
            return FileRemoval.NotFound;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await checkFiles.OfSmokeTest(releaseId, checkId)
                .SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken) is not { } file)
        {
            return FileRemoval.NotFound;
        }

        if (await checkFiles.HoldsClosedReleaseAsync(file, cancellationToken))
        {
            return FileRemoval.Frozen;
        }

        if (!IssueAttachmentService.MayRemove(
                file.CreatedBy == userId,
                await access.CanDoAsync(userId, release.ProjectId, Contribute, cancellationToken),
                await access.CanDoAsync(userId, release.ProjectId, Manage, cancellationToken)))
        {
            return FileRemoval.Forbidden;
        }

        db.Remove(file);
        audit.Record(
            release.ProjectId, userId, "release.file_removed", "release", release.Id,
            new JsonObject { ["filename"] = file.Filename }, time.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return FileRemoval.NotFound;
        }

        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.FilesRemovedBy(TrackerTelemetry.RemovedReason, 1);
        files.DeleteBytes([file.StorageKey]);
        return FileRemoval.Removed;
    }

    private async Task<ReleaseRow?> VisibleReleaseAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        await db.Set<ReleaseRow>().AsNoTracking()
            .SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken) is { } found
            && await scope.VisibleAsync(userId, found.ProjectId, cancellationToken) is not null
                ? found
                : null;

    private async Task<ReleaseStepOutcome> TracedAsync(
        Guid userId,
        ProjectEntity project,
        Guid releaseId,
        RecordedSmokeTest smoke,
        Guid? replaces,
        CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleaseCheckSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, project.Id);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, releaseId);
        try
        {
            var outcome = await LockedAsync(userId, project, releaseId, smoke, replaces, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>One transaction: the release and its current smoke test are read under the release's lock.</summary>
    private async Task<ReleaseStepOutcome> LockedAsync(
        Guid userId,
        ProjectEntity project,
        Guid releaseId,
        RecordedSmokeTest smoke,
        Guid? replaces,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockReleaseAsync(releaseId, cancellationToken);
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == releaseId, cancellationToken) is not { } release)
        {
            return new ReleaseStepOutcome.NotFound();
        }

        if (ReleaseStepRules.InProductionRefusal(
                Enum.Parse<ReleaseStatus>(release.Status), release.Version, release.ProductionAt is not null) is { } refused)
        {
            return new ReleaseStepOutcome.Refused(refused, null);
        }

        if ((await db.CurrentSmokeTestRowAsync(release, cancellationToken))?.Id != replaces)
        {
            return new ReleaseStepOutcome.Refused(new StepRefusal.CheckChanged(), null);
        }

        var now = time.GetUtcNow();
        var check = ReleaseCheckRow.SmokeTest(ids.NewId(), CompanyId, release.Id, smoke, userId, now);
        db.Add(check);
        audit.Record(
            project.Id, userId, "release.smoke_test_recorded", "release", release.Id,
            new JsonObject { ["result"] = check.Result, ["version"] = release.Version }, now);
        await db.SaveChangesAsync(cancellationToken);
        await files.ClaimNamedAsync(userId, project.Id, check.Note, AttachmentOwner.ReleaseCheck, check.Id, cancellationToken);
        var view = (await checkViews.SmokeTestsAsync(release.Id, [check], cancellationToken))[0];
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.ReleaseChecks.Add(
            1,
            new KeyValuePair<string, object?>(TrackerTelemetry.KindTag, TrackerTelemetry.SmokeKind),
            new KeyValuePair<string, object?>(TrackerTelemetry.ResultTag, smoke.Result.ToString().ToLowerInvariant()));
        LogRecorded(smoke.Result, release.Id, project.Id);
        return new ReleaseStepOutcome.Recorded(view);
    }

    [LoggerMessage(
        Level = LogLevel.Information, Message = "Recorded smoke test {Result} on release {ReleaseId} of project {ProjectId}")]
    private partial void LogRecorded(SmokeTestResult result, Guid releaseId, Guid projectId);
}
