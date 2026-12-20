using System.Net;
using Tcms.IntegrationTests.Acceptance.Media;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>Comment edit, comment delete and link issue on a key that names no issue (plan 035 B4).</summary>
[TestFixture]
public sealed class UnknownIssueKeyTests : MediaTest
{
    private const string NoSuchKey = "NOPE-999";

    [Test]
    public async Task Should_Answer404_When_TheKeyNamesNoIssue()
    {
        var issues = Api.Issues(World.Member.Session);

        var edited = await issues.EditCommentRawAsync(NoSuchKey, World.Member.Id, "Works for me.", Cancellation);
        var deleted = await issues.DeleteCommentRawAsync(NoSuchKey, World.Member.Id, Cancellation);
        var linked = await Api.IssueFiles(World.Member.Session).LinkRawAsync(NoSuchKey, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), edited.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), deleted.Content);
            Assert.That(linked.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), linked.Content);
        });
    }
}
