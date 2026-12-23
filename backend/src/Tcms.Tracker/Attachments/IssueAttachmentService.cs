using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using AttachmentView = Tcms.Http.Contract.Attachment;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The gated file operations of an issue: upload a draft, attach drafts by id, remove, download. Adding a file costs
/// <c>issue:write</c>; removing one costs <c>project:contribute</c> of its uploader and <c>project:settings</c> of anybody
/// else; reading one costs no more than reading the issue. Removing and downloading also reach the files of the issue's
/// verdicts (plan 043), which are not listed among its own, and of the findings logged to it (plan 046), which are listed
/// with the issue and never removed here.
/// </summary>
internal sealed class IssueAttachmentService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    IssueFiles files,
    CheckFiles checkFiles,
    FindingFiles findingFiles,
    IssueViews views,
    IAttachmentStore store,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids)
{
    /// <summary>The contract's <c>maxItems</c> of <c>draftIds</c>.</summary>
    public const int MaxDraftIds = 20;

    private const string WriteIssue = "issue:write";
    private const string Contribute = "project:contribute";
    private const string Manage = "project:settings";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TrackerGate<AttachmentView>> UploadAsync(
        Guid userId, Guid projectId, BlobUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        return await TracedAsync(
            TrackerTelemetry.AttachmentUploadSpan, userId, projectId,
            () => scope.GatedAsync(
                userId, projectId, WriteIssue, _ => StoreDraftAsync(userId, projectId, upload, cancellationToken),
                cancellationToken),
            gate => Outcome(gate, _ => "uploaded"));
    }

    /// <summary>Claims every id for the issue, or none of them.</summary>
    public async Task<TrackerGate<DraftClaim>> AttachAsync(
        Guid userId, string key, IReadOnlyList<Guid>? draftIds, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue)
        {
            return new TrackerGate<DraftClaim>.Unreachable();
        }

        return await TracedAsync(
            TrackerTelemetry.AttachmentClaimSpan, userId, issue.ProjectId,
            () => scope.GatedAsync(
                userId, issue.ProjectId, WriteIssue,
                project => ClaimAsync(userId, project, issue, draftIds, cancellationToken), cancellationToken),
            gate => Outcome(gate, claim => claim.Name));
    }

    public async Task<FileRemoval> RemoveAsync(Guid userId, string key, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue
            || await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is null)
        {
            return FileRemoval.NotFound;
        }

        return await TracedAsync(
            TrackerTelemetry.AttachmentRemoveSpan, userId, issue.ProjectId,
            () => RemoveFileAsync(userId, issue, attachmentId, cancellationToken),
            removal => removal.ToString().ToLowerInvariant());
    }

    /// <summary>
    /// Null for an issue the caller cannot see, an id that is no file of it, and a row whose bytes are gone: an empty 200 would
    /// hand over a corrupt file.
    /// </summary>
    public async Task<IssueFileDownload?> OpenAsync(
        Guid userId, string key, Guid attachmentId, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue
            || await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is null)
        {
            return null;
        }

        var file = await files.RowsOf(issue.Id).AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken)
            ?? await checkFiles.RowsOf(issue.Id).AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken)
            ?? (await findingFiles.LoggedToAsync(issue.Id, cancellationToken)).SingleOrDefault(row => row.Id == attachmentId);
        return file is not null && store.Open(file.StorageKey) is { } blob
            ? new IssueFileDownload(file.Filename, file.ContentType, blob)
            : null;
    }

    /// <summary>Whether the ids sent are as many as the contract allows.</summary>
    internal static bool Takes([NotNullWhen(true)] IReadOnlyList<Guid>? draftIds) =>
        draftIds is { Count: >= 1 and <= MaxDraftIds };

    /// <summary>The uploader may take their own file down while they contribute; a Manager may take down anybody's.</summary>
    internal static bool MayRemove(bool uploader, bool contributes, bool manages) => (uploader && contributes) || manages;

    private async Task<AttachmentView> StoreDraftAsync(
        Guid userId, Guid projectId, BlobUpload upload, CancellationToken cancellationToken)
    {
        var key = BlobUpload.Key(CompanyId, userId, ids);
        using var staged = await store.PutStreamAsync(key, upload.Content, cancellationToken);
        var draft = AttachmentRow.ForDraft(
            ids.NewId(), CompanyId, projectId, key, upload, staged.Written, userId, time.GetUtcNow());
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Add(draft);
        await db.SaveChangesAsync(cancellationToken);
        staged.Publish();
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.AttachmentSize.Record(draft.SizeBytes);
        return await files.DraftViewAsync(draft, cancellationToken);
    }

    private async Task<DraftClaim> ClaimAsync(
        Guid userId, ProjectEntity project, IssueRow issue, IReadOnlyList<Guid>? draftIds, CancellationToken cancellationToken)
    {
        if (!Takes(draftIds))
        {
            return new DraftClaim.Invalid(FieldErrors.One("draftIds", $"Send between 1 and {MaxDraftIds} draft ids."));
        }

        var wanted = draftIds.Distinct().ToList();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var claimed = await files.ClaimAsync(userId, project.Id, wanted, AttachmentOwner.Issue, issue.Id, cancellationToken);
        if (claimed != wanted.Count)
        {
            // Disposing the transaction takes back the ones that did claim.
            return new DraftClaim.NotYourDraft();
        }

        await transaction.CommitAsync(cancellationToken);
        return new DraftClaim.Attached(await views.ViewOfAsync(userId, issue, project, cancellationToken));
    }

    private async Task<FileRemoval> RemoveFileAsync(
        Guid userId, IssueRow issue, Guid attachmentId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var file = await files.RowsOf(issue.Id).SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken);
        if (file is null)
        {
            if ((await findingFiles.LoggedToAsync(issue.Id, cancellationToken)).Any(row => row.Id == attachmentId))
            {
                return FileRemoval.Logged;
            }

            file = await checkFiles.RowsOf(issue.Id).SingleOrDefaultAsync(row => row.Id == attachmentId, cancellationToken);
            if (file is null)
            {
                return FileRemoval.NotFound;
            }

            if (await checkFiles.HoldsClosedReleaseAsync(file, cancellationToken))
            {
                return FileRemoval.Frozen;
            }
        }

        var allowed = MayRemove(
            file.CreatedBy == userId,
            await access.CanDoAsync(userId, issue.ProjectId, Contribute, cancellationToken),
            await access.CanDoAsync(userId, issue.ProjectId, Manage, cancellationToken));
        if (!allowed)
        {
            return FileRemoval.Forbidden;
        }

        files.Remove(userId, issue, file);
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
        return FileRemoval.Removed;
    }

    /// <summary>One span around <paramref name="work"/>, tagged with its outcome or marked failed.</summary>
    private async Task<T> TracedAsync<T>(
        string span, Guid userId, Guid projectId, Func<Task<T>> work, Func<T, string> outcome)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var result = await work();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome(result));
            return result;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private static string Outcome<T>(TrackerGate<T> gate, Func<T, string> allowed) => gate switch
    {
        TrackerGate<T>.Allowed success => allowed(success.Value),
        TrackerGate<T>.Denied => "forbidden",
        _ => "notfound",
    };
}
