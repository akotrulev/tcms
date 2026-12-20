using Microsoft.AspNetCore.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Comments;
using IssueCommentRow = Tcms.Tracker.Persistence.IssueComment;

namespace Tcms.Tracker.UnitTests.Comments;

[TestFixture]
public sealed class ConversationAnswerTests
{
    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    [Test]
    public void Should_Answer403_When_CommentingIsDenied() =>
        Assert.That(StatusOf(CommentEndpoints.Answer(new TrackerGate<CommentWrite>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_TheCommentedIssueIsUnreachable() =>
        Assert.That(StatusOf(CommentEndpoints.Answer(new TrackerGate<CommentWrite>.Unreachable())), Is.EqualTo(404));

    private static IEnumerable<TestCaseData> Writes()
    {
        yield return new TestCaseData((object)new CommentWrite.Deleted(), 204).SetArgDisplayNames("deleted");
        yield return new TestCaseData((object)new CommentWrite.Missing(), 404).SetArgDisplayNames("missing");
        yield return new TestCaseData((object)new CommentWrite.NotTheAuthor(), 403).SetArgDisplayNames("not the author");
        yield return new TestCaseData((object)new CommentWrite.MayNotDelete(), 403).SetArgDisplayNames("may not delete");
    }

    [TestCaseSource(nameof(Writes))]
    public void Should_AnswerTheOutcomesStatus_When_ACommentIsChanged(object write, int status) =>
        Assert.That(
            StatusOf(CommentEndpoints.Answer(new TrackerGate<CommentWrite>.Allowed((CommentWrite)write))), Is.EqualTo(status));

    [Test]
    public void Should_KeepOnlyTheNewText_When_ACommentIsEdited()
    {
        var comment = IssueCommentRow.Write(default, default, default, "First", default, DateTimeOffset.UnixEpoch);
        var later = DateTimeOffset.UnixEpoch.AddHours(1);

        comment.Edit("Second", later);

        Assert.Multiple(() =>
        {
            Assert.That(comment.Body, Is.EqualTo("Second"));
            Assert.That(comment.EditedAt, Is.EqualTo(later.UtcDateTime));
            Assert.That(comment.CreatedAt, Is.EqualTo(DateTimeOffset.UnixEpoch.UtcDateTime));
        });
    }

    [Test]
    public void Should_Answer403_When_WatchingIsDenied() =>
        Assert.That(
            StatusOf(WatcherEndpoints.Answer(new TrackerGate<IReadOnlyList<UserRef>>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_NameNobody_When_TheCommentsAuthorIsNoLongerHere()
    {
        var offboarded = new Guid("00000000-0000-7000-8000-000000000009");
        var comment = IssueCommentRow.Write(default, default, default, "Hello", offboarded, DateTimeOffset.UnixEpoch);

        var view = CommentService.View(comment, new Dictionary<Guid, UserRef>(), []);

        Assert.That(view.Author, Is.Null);
    }

    [Test]
    public void Should_ListTheFilesGiven_When_ACommentIsRendered()
    {
        var comment = IssueCommentRow.Write(default, default, default, "Hello", default, DateTimeOffset.UnixEpoch);
        var file = new Attachment(comment.Id, "text/plain", "log.txt", default, 3, DateTimeOffset.UnixEpoch, null, "/content");

        var view = CommentService.View(comment, new Dictionary<Guid, UserRef>(), [file]);

        Assert.That(view.Attachments, Is.EqualTo(new[] { file }));
    }
}
