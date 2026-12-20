using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// AC10 and AC11 of <c>docs/specs/2026-12-12-media-on-issues-and-comments-design.md</c>: the author edits, the author or a
/// Manager deletes, and the files follow the comment (TP-013 for an edit, TP-019 to TP-021, TP-067 for an empty edit).
/// </summary>
[TestFixture]
public sealed class CommentLifecycleTests : MediaTest
{
    [Test, Category("AC10"), Category("TP-013")]
    public async Task Should_ClaimTheDraft_When_TheAuthorEditsTheCommentToNameIt()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Api.Issues(World.Member.Session).CommentAsync(key, "Fails on Safari.", Cancellation);
        var draft = await Flow.DraftAsync(World.Member.Session);

        var edited = await Api.Issues(World.Member.Session)
            .EditCommentAsync(key, comment.Id, $"Fails on Safari. {MediaText.Reference(draft)}", Cancellation);

        var row = await MediaRows.AttachmentAsync(World.Company, draft.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(edited.Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(row?.OwnerType, Is.EqualTo("ISSUE_COMMENT"));
            Assert.That(row?.OwnerId, Is.EqualTo(comment.Id));
        });
    }

    [Category("AC10"), Category("TP-019")]
    [TestCaseSource(typeof(CommentRows), nameof(CommentRows.NotTheAuthor))]
    public async Task Should_Answer403AndChangeNothing_When_SomebodyElseEdits(Func<MediaWorld, MediaPerson> who)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Api.Issues(World.Member.Session).CommentAsync(key, "Fails on Safari.", Cancellation);

        var response = await Api.Issues(who(World).Session).EditCommentRawAsync(key, comment.Id, "Works for me.", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var stored = (await Api.Issues(World.Member.Session).CommentsAsync(key, Cancellation)).Single();
        Assert.Multiple(() =>
        {
            Assert.That(stored.Body, Is.EqualTo("Fails on Safari."));
            Assert.That(stored.EditedAt, Is.Null);
        });
    }

    [Test, Category("AC10"), Category("TP-020")]
    public async Task Should_StampTheEditAndKeepNoEarlierVersion_When_TheAuthorEdits()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Api.Issues(World.Member.Session).CommentAsync(key, "The first wording", Cancellation);
        await Seed.CommentCreatedAtAsync(World.Company, comment.Id, TargetNow.AddHours(-1), Cancellation);

        var edited = await Api.Issues(World.Member.Session).EditCommentAsync(key, comment.Id, "The second wording", Cancellation);

        var thread = await Api.Issues(World.Member.Session).CommentsAsync(key, Cancellation);
        var held = await MediaRows.RowsHoldingAsync(World.Company, "The first wording", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(edited.EditedAt, Is.EqualTo(TargetNow));
            Assert.That(edited.CreatedAt, Is.EqualTo(TargetNow.AddHours(-1)));
            Assert.That(thread.Select(listed => listed.Body), Is.EqualTo(new[] { "The second wording" }));
            Assert.That(held, Is.Zero);
        });
    }

    [Test, Category("AC10"), Category("TP-020")]
    public async Task Should_TellNoWatcher_When_ACommentIsEdited()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Api.Issues(World.Member.Session).CommentAsync(key, "Fails on Safari.", Cancellation);
        await Api.Issues(World.Colleague.Session).WatchAsync(key, true, Cancellation);
        var before = await MediaRows.NoticeCountAsync(World.Company, Cancellation);

        var response = await Api.Issues(World.Member.Session)
            .EditCommentRawAsync(key, comment.Id, "Fails on Safari 19.", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await MediaRows.NoticeCountAsync(World.Company, Cancellation), Is.EqualTo(before));
    }

    [Category("AC10"), Category("TP-067")]
    [TestCase("")]
    [TestCase("   ")]
    public async Task Should_Answer400OnBody_When_TheEditIsEmpty(string body)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Api.Issues(World.Member.Session).CommentAsync(key, "Fails on Safari.", Cancellation);

        var response = await Api.Issues(World.Member.Session).EditCommentRawAsync(key, comment.Id, body, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var stored = (await Api.Issues(World.Member.Session).CommentsAsync(key, Cancellation)).Single();
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "body" }));
            Assert.That(stored.Body, Is.EqualTo("Fails on Safari."));
        });
    }

    [Category("AC11"), Category("TP-021")]
    [TestCaseSource(typeof(CommentRows), nameof(CommentRows.MayDelete))]
    public async Task Should_DeleteTheCommentAndItsFiles_When_TheCallerMay(Func<MediaFlow, Task<(string Author, string Remover)>> tokens)
    {
        var (author, remover) = await tokens(Flow);
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Flow.CommentWithFileAsync(author, key);
        var stored = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Single(row => row.Id == comment.FileId);

        var response = await Api.Issues(remover).DeleteCommentRawAsync(key, comment.CommentId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var thread = await Api.Issues(World.Member.Session).CommentsAsync(key, Cancellation);
        var issue = await Api.Issues(World.Member.Session).GetAsync(key, Cancellation);
        var left = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(thread, Is.Empty);
            Assert.That(issue.Attachments, Is.Empty);
            Assert.That(left, Is.Empty);
            Assert.That(Blobs.Exists(stored.StorageKey), Is.False);
        });
    }

    [Category("AC11"), Category("TP-021")]
    [TestCaseSource(typeof(CommentRows), nameof(CommentRows.MayNotDelete))]
    public async Task Should_Answer403AndKeepTheComment_When_TheCallerMayNotDelete(
        Func<MediaFlow, Task<(string Author, string Remover)>> tokens)
    {
        var (author, remover) = await tokens(Flow);
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Flow.CommentWithFileAsync(author, key);

        var response = await Api.Issues(remover).DeleteCommentRawAsync(key, comment.CommentId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var thread = await Api.Issues(World.Member.Session).CommentsAsync(key, Cancellation);
        var stored = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Single(row => row.Id == comment.FileId);
        Assert.Multiple(() =>
        {
            Assert.That(thread.Select(listed => listed.Id), Is.EqualTo(new[] { comment.CommentId }));
            Assert.That(Blobs.Exists(stored.StorageKey), Is.True);
        });
    }

    [Test, Category("AC11"), Category("TP-021")]
    public async Task Should_RecordTheDeletionInTheAuditTrail_When_ACommentIsDeleted()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Api.Issues(World.Member.Session).CommentAsync(key, "Fails on Safari.", Cancellation);
        var before = (await MediaRows.AuditAsync(World.Company, Cancellation)).Select(line => line.Id).ToHashSet();

        var response = await Api.Issues(World.Manager.Session).DeleteCommentRawAsync(key, comment.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var written = (await MediaRows.AuditAsync(World.Company, Cancellation))
            .Where(line => !before.Contains(line.Id)
                && $"{line.Targets} {line.Changes}".Contains(comment.Id.ToString("D"), StringComparison.Ordinal))
            .ToList();
        Assert.That(written, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(written[0].ActorUserId, Is.EqualTo(World.Manager.Id));
            Assert.That(written[0].ProjectId, Is.EqualTo(World.Project));
        });
    }

    [Test, Category("AC10"), Category("AC11"), Category("TP-019"), Category("TP-021")]
    public async Task Should_Answer404AndChangeNothing_When_TheCommentIsNamedUnderAnotherIssuesKey()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var other = await Flow.IssueAsync(World.Member.Session);
        var issues = Api.Issues(World.Member.Session);
        var comment = await issues.CommentAsync(key, "Fails on Safari.", Cancellation);

        var edited = await issues.EditCommentRawAsync(other, comment.Id, "Works for me.", Cancellation);
        var deleted = await issues.DeleteCommentRawAsync(other, comment.Id, Cancellation);

        var thread = await issues.CommentsAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), edited.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), deleted.Content);
            Assert.That(thread.Select(listed => listed.Body), Is.EqualTo(new[] { "Fails on Safari." }));
        });
    }
}
