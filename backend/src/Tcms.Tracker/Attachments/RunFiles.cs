using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The files of runbook run results (plan 045): served and removed on their run's paths, gated here.
/// </summary>
internal sealed partial class RunFiles(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    IssueFiles files,
    IAttachmentStore store,
    TrackerAudit audit,
    TimeProvider time,
    ILogger<RunFiles> logger)
{
    private const string Contribute = "project:contribute";
    private const string Manage = "project:settings";

    public static string Url(Guid releaseId, Guid runId, Guid attachmentId) =>
        $"/api/v1/releases/{releaseId:D}/runbook-runs/{runId:D}/attachments/{attachmentId:D}/content";

    /// <summary>The files of the results, oldest upload first.</summary>
    public async Task<IReadOnlyList<AttachmentRow>> OfResultsAsync(
        IReadOnlyCollection<Guid> resultIds, CancellationToken cancellationToken)
    {
        var onResult = AttachmentOwner.RunResult.ColumnValue();
        return await db.Set<AttachmentRow>().AsNoTracking()
            .Where(file => file.OwnerType == onResult && resultIds.Contains(file.OwnerId))
            .OrderBy(file => file.CreatedAt).ThenBy(file => file.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Null for a run the caller cannot see, an id that is no file of it, and a row whose bytes are gone: an empty 200 would
    /// hand over a corrupt file.
    /// </summary>
    public async Task<IssueFileDownload?> OpenAsync(
        Guid userId, Guid releaseId, Guid runId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await VisibleRunAsync(userId, releaseId, runId, cancellationToken) is null)
        {
            return null;
        }

        var file = await OfRun(runId).AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken);
        return file is not null && store.Open(file.StorageKey) is { } blob
            ? new IssueFileDownload(file.Filename, file.ContentType, blob)
            : null;
    }

    /// <summary>
    /// A hard delete, refused while a logged finding cites the file's result (plan 046: the issue shows that file) and once the
    /// release is closed.
    /// </summary>
    public async Task<FileRemoval> RemoveAsync(
        Guid userId, Guid releaseId, Guid runId, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await VisibleRunAsync(userId, releaseId, runId, cancellationToken) is not { } run)
        {
            return FileRemoval.NotFound;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var file = await OfRun(runId).SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken);
        if (file is null)
        {
            return FileRemoval.NotFound;
        }

        // The findings before the release, the order a log takes them in.
        if (await CitedByLoggedFindingAsync(runId, file.OwnerId, cancellationToken))
        {
            return FileRemoval.Logged;
        }

        // Holds the release against a close until the delete commits.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR SHARE", cancellationToken);
        var closed = await db.Set<ReleaseRow>()
            .AnyAsync(row => row.Id == releaseId && row.Status == nameof(ReleaseStatus.CLOSED), cancellationToken);
        var refusal = Refusal(
            closed,
            IssueAttachmentService.MayRemove(
                file.CreatedBy == userId,
                await access.CanDoAsync(userId, run.ProjectId, Contribute, cancellationToken),
                await access.CanDoAsync(userId, run.ProjectId, Manage, cancellationToken)));
        if (refusal is { } refused)
        {
            return refused;
        }

        db.Remove(file);
        audit.Record(
            run.ProjectId, userId, "release.file_removed", "release", releaseId,
            new JsonObject { ["runId"] = runId, ["filename"] = file.Filename }, time.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Somebody else removed it between the read and the delete.
            return FileRemoval.NotFound;
        }

        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.FilesRemovedBy(TrackerTelemetry.RemovedReason, 1);
        files.DeleteBytes([file.StorageKey]);
        LogRemoved(attachmentId, runId);
        return FileRemoval.Removed;
    }

    /// <summary>Why a removal is refused, or null. A closed release's evidence stays, whoever asks.</summary>
    internal static FileRemoval? Refusal(bool closed, bool mayRemove)
    {
        if (closed)
        {
            return FileRemoval.Frozen;
        }

        return mayRemove ? null : FileRemoval.Forbidden;
    }

    /// <summary>
    /// Holds the findings that cite the result until the delete commits, so none of them is logged meanwhile; a log already
    /// under way is waited for, and then seen.
    /// </summary>
    private async Task<bool> CitedByLoggedFindingAsync(Guid runId, Guid resultId, CancellationToken cancellationToken)
    {
        var testId = await db.Set<RunbookRunResultRow>()
            .Where(result => result.Id == resultId)
            .Select(result => result.TestId)
            .SingleAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM release_finding WHERE run_id = {runId} AND test_id = {testId} FOR SHARE", cancellationToken);
        return await db.Set<ReleaseFindingRow>().AnyAsync(
            finding => finding.RunId == runId && finding.TestId == testId
                && finding.Status == nameof(FindingStatus.LOGGED),
            cancellationToken);
    }

    /// <summary>The run, when it is the release's and the caller may see its project.</summary>
    private async Task<RunbookRunRow?> VisibleRunAsync(
        Guid userId, Guid releaseId, Guid runId, CancellationToken cancellationToken) =>
        await db.Set<RunbookRunRow>().AsNoTracking()
            .SingleOrDefaultAsync(run => run.Id == runId && run.ReleaseId == releaseId, cancellationToken) is { } found
        && await scope.VisibleAsync(userId, found.ProjectId, cancellationToken) is not null
            ? found
            : null;

    private IQueryable<AttachmentRow> OfRun(Guid runId)
    {
        var onResult = AttachmentOwner.RunResult.ColumnValue();
        var results = db.Set<RunbookRunResultRow>().Where(result => result.RunId == runId).Select(result => result.Id);
        return db.Set<AttachmentRow>().Where(file => file.OwnerType == onResult && results.Contains(file.OwnerId));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed file {AttachmentId} of run {RunId}")]
    private partial void LogRemoved(Guid attachmentId, Guid runId);
}
