using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using AttachmentView = Tcms.Http.Contract.Attachment;
using IssueCommentRow = Tcms.Tracker.Persistence.IssueComment;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The attachment rows of issues and their comments: listed, claimed from drafts, and removed. Ungated: the caller has passed
/// the project gate. A removal commits its rows before <see cref="DeleteBytes"/> runs, so a failure between the two leaves
/// bytes and never a row naming nothing.
/// </summary>
internal sealed partial class IssueFiles(
    TcmsDbContext db,
    IAttachmentStore store,
    IPeopleDirectory people,
    TrackerAudit audit,
    ICompanyContext companyContext,
    AfterCommit afterCommit,
    TimeProvider time,
    ILogger<IssueFiles> logger)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The address an issue's file is served at. A comment's file is served through its issue too.</summary>
    public static string Url(string issueKey, Guid attachmentId) =>
        $"/api/v1/issues/{issueKey}/attachments/{attachmentId:D}/content";

    /// <summary>Every file of the issue and of its comments.</summary>
    public IQueryable<AttachmentRow> RowsOf(Guid issueId)
    {
        var onIssue = AttachmentOwner.Issue.ColumnValue();
        var onComment = AttachmentOwner.IssueComment.ColumnValue();
        var comments = db.Set<IssueCommentRow>().Where(comment => comment.IssueId == issueId).Select(comment => comment.Id);
        return db.Set<AttachmentRow>().Where(file =>
            (file.OwnerType == onIssue && file.OwnerId == issueId)
            || (file.OwnerType == onComment && comments.Contains(file.OwnerId)));
    }

    /// <summary><see cref="RowsOf"/> as the wire has them, oldest first; a comment's file carries its comment's id.</summary>
    public async Task<IReadOnlyList<AttachmentView>> OfIssueAsync(Guid issueId, string issueKey, CancellationToken cancellationToken)
    {
        var rows = await RowsOf(issueId).AsNoTracking()
            .OrderBy(file => file.CreatedAt).ThenBy(file => file.Id)
            .ToListAsync(cancellationToken);
        return await ViewsAsync(rows, file => Url(issueKey, file.Id), cancellationToken);
    }

    /// <summary>The names of the files <see cref="RowsOf"/> holds for each of several issues, oldest first, in two reads.</summary>
    public async Task<ILookup<Guid, string>> NamesOfAsync(
        IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        var onIssue = AttachmentOwner.Issue.ColumnValue();
        var onComment = AttachmentOwner.IssueComment.ColumnValue();
        var issueOfComment = await db.Set<IssueCommentRow>().AsNoTracking()
            .Where(comment => issueIds.Contains(comment.IssueId))
            .ToDictionaryAsync(comment => comment.Id, comment => comment.IssueId, cancellationToken);
        var commentIds = issueOfComment.Keys.ToList();
        var rows = await db.Set<AttachmentRow>().AsNoTracking()
            .Where(file => (file.OwnerType == onIssue && issueIds.Contains(file.OwnerId))
                || (file.OwnerType == onComment && commentIds.Contains(file.OwnerId)))
            .OrderBy(file => file.CreatedAt).ThenBy(file => file.Id)
            .ToListAsync(cancellationToken);
        return rows.ToLookup(
            file => file.OwnerType == onComment ? issueOfComment[file.OwnerId] : file.OwnerId, file => file.Filename);
    }

    /// <summary>A draft as its uploader is answered: nothing serves it, so its <c>url</c> is empty (plan 035 D16).</summary>
    public async Task<AttachmentView> DraftViewAsync(AttachmentRow draft, CancellationToken cancellationToken) =>
        (await ViewsAsync([draft], _ => string.Empty, cancellationToken))[0];

    /// <summary>Claims the drafts <paramref name="text"/> names; every other id in it is left as it is.</summary>
    public Task<int> ClaimNamedAsync(
        Guid userId, Guid projectId, string? text, AttachmentOwner owner, Guid ownerId, CancellationToken cancellationToken) =>
        ClaimAsync(userId, projectId, MarkdownReferences.In(text), owner, ownerId, cancellationToken);

    /// <summary>
    /// Gives <paramref name="owner"/> each of <paramref name="ids"/> that is a draft of this caller in this project, and answers
    /// how many that was. One conditional <c>UPDATE</c>: of two saves naming one draft at once, the second waits on the row,
    /// finds it no draft any more and writes nothing.
    /// </summary>
    public async Task<int> ClaimAsync(
        Guid userId,
        Guid projectId,
        IReadOnlyList<Guid> ids,
        AttachmentOwner owner,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return 0;
        }

        var draft = AttachmentOwner.Draft.ColumnValue();
        var claimedBy = owner.ColumnValue();
        var claimed = await db.Set<AttachmentRow>()
            .Where(file => ids.Contains(file.Id) && file.OwnerType == draft && file.OwnerId == userId && file.ProjectId == projectId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(file => file.OwnerType, claimedBy).SetProperty(file => file.OwnerId, ownerId),
                cancellationToken);
        if (claimed > 0)
        {
            await afterCommit.RunAsync(
                db,
                _ =>
                {
                    TrackerTelemetry.FilesClaimed.Add(claimed);
                    return Task.CompletedTask;
                },
                cancellationToken);
        }

        return claimed;
    }

    /// <summary>One file's row and the audit line naming it, both left for the caller's save.</summary>
    public void Remove(Guid userId, IssueRow issue, AttachmentRow file)
    {
        db.Remove(file);
        audit.Record(
            issue.ProjectId, userId, "issue.file_removed", "issue", issue.Id,
            new JsonObject { ["key"] = issue.IssueKey, ["filename"] = file.Filename }, time.GetUtcNow());
    }

    /// <summary><see cref="Remove"/> for every file of the issue and its comments, answering the keys their bytes are under.</summary>
    public async Task<IReadOnlyList<string>> RemoveAllAsync(Guid userId, IssueRow issue, CancellationToken cancellationToken)
    {
        var files = await RowsOf(issue.Id).ToListAsync(cancellationToken);
        foreach (var file in files)
        {
            Remove(userId, issue, file);
        }

        return files.Select(file => file.StorageKey).ToList();
    }

    /// <summary>
    /// <see cref="Remove"/> for every file of one comment, answering the keys their bytes are under. Call it inside the
    /// transaction that has already deleted the comment's row: an edit of that comment can then claim nothing more. The rows are
    /// first updated to what they already say, which locks them, so a removal of one waits instead of failing this delete.
    /// </summary>
    public async Task<IReadOnlyList<string>> RemoveOfCommentAsync(
        Guid userId, IssueRow issue, Guid commentId, CancellationToken cancellationToken)
    {
        var onComment = AttachmentOwner.IssueComment.ColumnValue();
        var held = db.Set<AttachmentRow>().Where(file => file.OwnerType == onComment && file.OwnerId == commentId);
        await held.ExecuteUpdateAsync(set => set.SetProperty(file => file.OwnerId, commentId), cancellationToken);
        var rows = await held.ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            Remove(userId, issue, row);
        }

        return rows.Select(row => row.StorageKey).ToList();
    }

    /// <summary>
    /// Deletes the company's drafts past <see cref="DraftSweeper.DraftLifetime"/>. Each row is deleted on its own and only
    /// while it is still a draft, so a file claimed since the read keeps its row and its bytes.
    /// </summary>
    public async Task<int> SweepDraftsAsync(CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.DraftSweepSpan);
        var expired = DraftSweeper.Expired(time.GetUtcNow());
        var candidates = await db.Set<AttachmentRow>().AsNoTracking().Where(expired)
            .Select(file => new { file.Id, file.StorageKey })
            .ToListAsync(cancellationToken);
        var swept = 0;
        foreach (var candidate in candidates)
        {
            if (await db.Set<AttachmentRow>().Where(expired).Where(file => file.Id == candidate.Id)
                    .ExecuteDeleteAsync(cancellationToken) == 0)
            {
                continue;
            }

            swept++;
            DeleteBytes([candidate.StorageKey]);
        }

        activity?.SetTag(TrackerTelemetry.RowsTag, swept);
        if (swept > 0)
        {
            TrackerTelemetry.FilesRemovedBy(TrackerTelemetry.DraftExpiredReason, swept);
            LogSwept(swept);
        }

        return swept;
    }

    /// <summary>
    /// The bytes of rows already committed as gone. One that cannot be deleted is left for an operator: logged and counted, and
    /// the rest are still deleted.
    /// </summary>
    public void DeleteBytes(IReadOnlyList<string> storageKeys)
    {
        foreach (var key in storageKeys)
        {
            try
            {
                store.Delete(key);
            }
            catch (IOException failure)
            {
                TrackerTelemetry.FilesOrphaned.Add(1);
                LogOrphaned(failure, key);
            }
        }
    }

    /// <summary>Rows as the wire has them, in the order given, each served at <paramref name="url"/>.</summary>
    public async Task<IReadOnlyList<AttachmentView>> ViewsAsync(
        IReadOnlyList<AttachmentRow> rows, Func<AttachmentRow, string> url, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var uploaders = await people.ResolveAsync(
            CompanyId, rows.Select(file => file.CreatedBy).OfType<Guid>().ToHashSet(), cancellationToken);
        var onComment = AttachmentOwner.IssueComment.ColumnValue();
        return rows
            .Select(file => new AttachmentView(
                commentId: file.OwnerType == onComment ? file.OwnerId : null,
                contentType: file.ContentType,
                filename: file.Filename,
                id: file.Id,
                sizeBytes: file.SizeBytes,
                uploadedAt: Instant.Of(file.CreatedAt),
                uploadedBy: file.CreatedBy is { } uploader ? uploaders.GetValueOrDefault(uploader) : null,
                url: url(file)))
            .ToList();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed {Count} expired drafts")]
    private partial void LogSwept(int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The row is gone and its bytes are not: delete {StorageKey} by hand")]
    private partial void LogOrphaned(Exception failure, string storageKey);
}
