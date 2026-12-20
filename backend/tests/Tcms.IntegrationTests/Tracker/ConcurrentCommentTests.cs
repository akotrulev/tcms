using System.Net;
using Tcms.IntegrationTests.Acceptance.Media;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>An edit or a delete that finds its comment deleted under it says so, and records nothing.</summary>
[TestFixture]
public sealed class ConcurrentCommentTests : MediaTest
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task Should_Answer404AndRecordNothing_When_TheCommentIsDeletedByAnotherRequestMeanwhile(bool deleting)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var issues = Api.Issues(World.Member.Session);
        var comment = await issues.CommentAsync(key, "Fails on Safari.", Cancellation);
        var before = (await MediaRows.AuditAsync(World.Company, Cancellation)).Count;
        await using var other = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, comment.Id, "DELETE FROM issue_comment WHERE id = @run", Cancellation);

        var request = deleting
            ? issues.DeleteCommentRawAsync(key, comment.Id, Cancellation)
            : issues.EditCommentRawAsync(key, comment.Id, "Fails on Safari 19.", Cancellation);
        await other.AwaitWaitersAsync(1, request, Cancellation);
        await other.CommitAsync(Cancellation);
        var response = await request;

        var after = (await MediaRows.AuditAsync(World.Company, Cancellation)).Count;
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(after, Is.EqualTo(before), "audit rows");
        });
    }
}
