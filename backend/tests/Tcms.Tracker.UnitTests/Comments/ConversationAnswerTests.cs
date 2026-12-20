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
