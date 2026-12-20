using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Issues;
using AttachmentView = Tcms.Http.Contract.Attachment;
using IssueCommentRow = Tcms.Tracker.Persistence.IssueComment;
using IssueCommentView = Tcms.Http.Contract.IssueComment;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueWatcherRow = Tcms.Tracker.Persistence.IssueWatcher;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Comments;

/// <summary>
/// An issue's conversation — the Java <c>CommentService</c>. Commenting follows the issue, in the same save, or a thread dies with
/// nobody hearing it. It costs <c>issue:write</c>, as every other issue write does
/// (~~a comment key of its own, which a viewer held~~ → one key, plan 034).
/// </summary>
internal sealed class CommentService(
    TcmsDbContext db,
    ProjectScope scope,
    IPeopleDirectory people,
    IssueFiles files,
    TrackerAudit audit,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string WriteIssue = "issue:write";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Oldest first. Null when the key names nothing or its project is not reachable.</summary>
    public async Task<IReadOnlyList<IssueCommentView>?> ListAsync(Guid userId, string key, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue
            || await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is null)
        {
            return null;
        }

        var written = await db.Set<IssueCommentRow>().AsNoTracking()
            .Where(comment => comment.IssueId == issue.Id)
            .OrderBy(comment => comment.CreatedAt).ThenBy(comment => comment.Id)
            .ToListAsync(cancellationToken);
        var authors = await AuthorsAsync(written, cancellationToken);
        var held = (await files.OfIssueAsync(issue.Id, issue.IssueKey, cancellationToken)).ToLookup(file => file.CommentId);
        return written.Select(comment => View(comment, authors, held[comment.Id])).ToList();
    }

    public async Task<TrackerGate<CommentWrite>> AddAsync(
        Guid userId, string key, string? body, CancellationToken cancellationToken) =>
        await db.LiveByKeyAsync(key, cancellationToken) is { } issue
            ? await scope.GatedAsync(
                userId, issue.ProjectId, WriteIssue,
                project => WriteAsync(userId, project, issue, body, cancellationToken), cancellationToken)
            : new TrackerGate<CommentWrite>.Unreachable();

    private async Task<CommentWrite> WriteAsync(
        Guid userId, ProjectEntity project, IssueRow issue, string? body, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return new CommentWrite.Invalid(FieldErrors.One("body", "Write something first."));
        }

        var now = time.GetUtcNow();
        var written = IssueCommentRow.Write(ids.NewId(), CompanyId, issue.Id, body.Trim(), userId, now);
        db.Add(written);
        // Only when not already following: the watcher list is ordered by when each began.
        if (!await db.Set<IssueWatcherRow>().AnyAsync(
                watcher => watcher.IssueId == issue.Id && watcher.UserId == userId, cancellationToken))
        {
            db.Add(IssueWatcherRow.Follow(CompanyId, issue.Id, userId, now));
        }

        audit.Record(
            project.Id, userId, "issue.commented", "issue", issue.Id,
            new JsonObject { ["key"] = issue.IssueKey, ["commentId"] = written.Id.ToString() }, now);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var claimed = await files.ClaimNamedAsync(
            userId, project.Id, written.Body, AttachmentOwner.IssueComment, written.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var held = claimed == 0 ? [] : await files.OfIssueAsync(issue.Id, issue.IssueKey, cancellationToken);
        return new CommentWrite.Created(View(
            written, await AuthorsAsync([written], cancellationToken), held.Where(file => file.CommentId == written.Id)));
    }

    private Task<IReadOnlyDictionary<Guid, UserRef>> AuthorsAsync(
        IReadOnlyList<IssueCommentRow> comments, CancellationToken cancellationToken) =>
        people.ResolveAsync(
            CompanyId, comments.Select(comment => comment.CreatedBy).OfType<Guid>().ToHashSet(), cancellationToken);

    /// <summary>
    /// A comment nobody here is named for has a null author: an account offboarded since, or an imported one whose source author
    /// matched nobody and is kept as <c>externalAuthor</c>.
    /// </summary>
    internal static IssueCommentView View(
        IssueCommentRow comment, IReadOnlyDictionary<Guid, UserRef> authors, IEnumerable<AttachmentView> attachments) =>
        new(
            attachments: attachments.ToList(),
            author: comment.CreatedBy is { } author ? authors.GetValueOrDefault(author) : null,
            body: comment.Body,
            createdAt: Instant.Of(comment.CreatedAt),
            editedAt: Instant.Of(comment.EditedAt),
            externalAuthor: comment.ExternalAuthor,
            id: comment.Id);
}
