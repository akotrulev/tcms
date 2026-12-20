using System.Net;
using Tcms.IntegrationTests.Acceptance.Media;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>Two removals of one file: the one that finds the row gone under it says so, and records nothing.</summary>
[TestFixture]
public sealed class ConcurrentRemovalTests : MediaTest
{
    [Test]
    public async Task Should_Answer404AndRecordNothing_When_TheFileIsRemovedByAnotherRequestMeanwhile()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key);
        var before = (await MediaRows.AuditAsync(World.Company, Cancellation)).Count;
        await using var other = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, file.Id, "DELETE FROM attachment WHERE id = @run", Cancellation);

        var removal = Api.IssueFiles(World.Member.Session).RemoveRawAsync(key, file.Id, Cancellation);
        await other.AwaitWaitersAsync(1, removal, Cancellation);
        await other.CommitAsync(Cancellation);
        var response = await removal;

        var after = (await MediaRows.AuditAsync(World.Company, Cancellation)).Count;
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(after, Is.EqualTo(before), "audit rows");
        });
    }
}
