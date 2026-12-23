using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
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
/// (~~a comment key of its own, which a viewer held~~ → one key, plan 034). Editing is the author's alone; deleting costs
/// <c>project:contribute</c> of the author and <c>project:settings</c> of anybody else (plan 035 §2).
/// </summary>
internal sealed class CommentService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    IPeopleDirectory people,
    IssueFiles files,
    TrackerAudit audit,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string WriteIssue = "issue:write";
    private const string Contribute = "project:contribute";
    private const string Manage = "project:settings";
    private const string Empty = "Write something first.";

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
            return new CommentWrite.Invalid(FieldErrors.One("body", Empty));
        }

        var written = await StageAsync(userId, project.Id, issue, body.Trim(), time.GetUtcNow(), cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var claimed = await files.ClaimNamedAsync(
            userId, project.Id, written.Body, AttachmentOwner.IssueComment, written.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var held = claimed == 0 ? [] : await files.OfIssueAsync(issue.Id, issue.IssueKey, cancellationToken);
        return new CommentWrite.Created(View(
            written, await AuthorsAsync([written], cancellationToken), held.Where(file => file.CommentId == written.Id)));
    }

    /// <summary>
    /// Adds one comment to the caller's unit of work, with its author as a watcher and its audit line. Nothing is saved, no
    /// draft is claimed and no gate is asked: the caller has passed its own.
    /// </summary>
    internal async Task<IssueCommentRow> StageAsync(
        Guid userId, Guid projectId, IssueRow issue, string body, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var written = IssueCommentRow.Write(ids.NewId(), CompanyId, issue.Id, body, userId, now);
        db.Add(written);
        // Only when not already following: the watcher list is ordered by when each began.
        if (!await db.Set<IssueWatcherRow>().AnyAsync(
                watcher => watcher.IssueId == issue.Id && watcher.UserId == userId, cancellationToken))
        {
            db.Add(IssueWatcherRow.Follow(CompanyId, issue.Id, userId, now));
        }

        audit.Record(
            projectId, userId, "issue.commented", "issue", issue.Id,
            new JsonObject { ["key"] = issue.IssueKey, ["commentId"] = written.Id.ToString() }, now);
        return written;
    }

    /// <summary>A text change and nothing else: no watcher is added and no notice is sent.</summary>
    public async Task<TrackerGate<CommentWrite>> EditAsync(
        Guid userId, string key, Guid commentId, string? body, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue)
        {
            return new TrackerGate<CommentWrite>.Unreachable();
        }

        return await TracedAsync(
            TrackerTelemetry.CommentEditSpan, userId, issue.ProjectId,
            () => scope.GatedAsync(
                userId, issue.ProjectId, WriteIssue,
                project => RewriteAsync(userId, project, issue, commentId, body, cancellationToken), cancellationToken));
    }

    public async Task<TrackerGate<CommentWrite>> DeleteAsync(
        Guid userId, string key, Guid commentId, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue
            || await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is null)
        {
            return new TrackerGate<CommentWrite>.Unreachable();
        }

        return await TracedAsync(
            TrackerTelemetry.CommentDeleteSpan, userId, issue.ProjectId,
            async () => new TrackerGate<CommentWrite>.Allowed(
                await RemoveAsync(userId, issue, commentId, cancellationToken)));
    }

    private async Task<CommentWrite> RewriteAsync(
        Guid userId, ProjectEntity project, IssueRow issue, Guid commentId, string? body, CancellationToken cancellationToken)
    {
        var comment = await db.Set<IssueCommentRow>()
            .SingleOrDefaultAsync(row => row.Id == commentId && row.IssueId == issue.Id, cancellationToken);
        if (comment is null)
        {
            return new CommentWrite.Missing();
        }

        if (comment.CreatedBy != userId)
        {
            return new CommentWrite.NotTheAuthor();
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return new CommentWrite.Invalid(FieldErrors.One("body", Empty));
        }

        comment.Edit(body.Trim(), time.GetUtcNow());
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Deleted between the read and the write.
            return new CommentWrite.Missing();
        }

        await files.ClaimNamedAsync(
            userId, project.Id, comment.Body, AttachmentOwner.IssueComment, comment.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var held = await files.OfIssueAsync(issue.Id, issue.IssueKey, cancellationToken);
        return new CommentWrite.Updated(View(
            comment, await AuthorsAsync([comment], cancellationToken), held.Where(file => file.CommentId == comment.Id)));
    }

    /// <summary>The comment's row goes first, then its files' rows, in one transaction; the bytes after it commits.</summary>
    private async Task<CommentWrite> RemoveAsync(
        Guid userId, IssueRow issue, Guid commentId, CancellationToken cancellationToken)
    {
        var comments = db.Set<IssueCommentRow>().Where(row => row.Id == commentId && row.IssueId == issue.Id);
        if (await comments.AsNoTracking().SingleOrDefaultAsync(cancellationToken) is not { } comment)
        {
            return new CommentWrite.Missing();
        }

        var allowed = IssueAttachmentService.MayRemove(
            comment.CreatedBy == userId,
            await access.CanDoAsync(userId, issue.ProjectId, Contribute, cancellationToken),
            await access.CanDoAsync(userId, issue.ProjectId, Manage, cancellationToken));
        if (!allowed)
        {
            return new CommentWrite.MayNotDelete();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await comments.ExecuteDeleteAsync(cancellationToken) == 0)
        {
            return new CommentWrite.Missing();
        }

        var keys = await files.RemoveOfCommentAsync(userId, issue, commentId, cancellationToken);
        audit.Record(
            issue.ProjectId, userId, "issue.comment_deleted", "issue", issue.Id,
            new JsonObject { ["key"] = issue.IssueKey, ["commentId"] = commentId.ToString() }, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.FilesRemovedBy(TrackerTelemetry.CommentDeletedReason, keys.Count);
        files.DeleteBytes(keys);
        return new CommentWrite.Deleted();
    }

    /// <summary>One span around <paramref name="work"/>, tagged with its outcome or marked failed.</summary>
    private async Task<TrackerGate<CommentWrite>> TracedAsync(
        string span, Guid userId, Guid projectId, Func<Task<TrackerGate<CommentWrite>>> work)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var gate = await work();
            activity?.SetTag(TelemetryAttributes.Outcome, Outcome(gate));
            return gate;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private static string Outcome(TrackerGate<CommentWrite> gate) => gate switch
    {
        TrackerGate<CommentWrite>.Allowed { Value: var write } => write.GetType().Name.ToLowerInvariant(),
        TrackerGate<CommentWrite>.Denied => "forbidden",
        _ => "notfound",
    };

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
