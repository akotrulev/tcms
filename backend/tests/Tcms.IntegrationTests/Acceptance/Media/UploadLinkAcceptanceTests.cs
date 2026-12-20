using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// AC16 (and AC4, AC13 and AC18 on the link) of <c>docs/specs/2026-12-12-media-on-issues-and-comments-design.md</c>: a link
/// that takes one file, for 15 minutes, with no other credential (TP-007, TP-026 and TP-029 for a link, TP-051, TP-052,
/// TP-065, TP-066). An expiry is crossed by moving the row's <c>expires_at</c>, never the shared clock.
/// </summary>
[TestFixture]
public sealed class UploadLinkAcceptanceTests : MediaTest
{
    private StorageHost fullDisk = null!;

    [OneTimeSetUp]
    public void StartTheFullDiskHost()
    {
        fullDisk = StorageHost.Full(Suite.Postgres.AppConnectionStringPooled);
    }

    [OneTimeTearDown]
    public async Task StopTheFullDiskHost()
    {
        await fullDisk.DisposeAsync();
    }

    [Test, Category("AC16"), Category("TP-007")]
    public async Task Should_PutTheFileOnTheIssue_When_ItIsSentToTheLinkAndClaimed()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);

        var draft = await Api.UploadLinks.SendAsync(
            link.Url, "trace.log", "text/plain", Encoding.UTF8.GetBytes("hello world"), Cancellation);
        var issue = await Api.IssueFiles(World.Member.Session).AttachAsync(key, [draft.Id], Cancellation);

        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, draft.Id, null, Cancellation);
        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        Assert.Multiple(() =>
        {
            Assert.That(draft.Filename, Is.EqualTo("trace.log"));
            Assert.That(draft.ContentType, Is.EqualTo("text/plain"));
            Assert.That(draft.SizeBytes, Is.EqualTo(11));
            Assert.That(draft.Url, Is.Empty);
            Assert.That(draft.UploadedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(issue.Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(served.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("hello world")));
        });
    }

    [Test, Category("AC16"), Category("TP-051")]
    public async Task Should_GiveALinkFor15Minutes_When_AMemberAsks()
    {
        var key = await Flow.IssueAsync(World.Member.Session);

        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(link.ExpiresAt, Is.EqualTo(TargetNow.AddMinutes(15)));
            Assert.That(link.Url, Does.Match("^https?://[^/]+/api/v1/upload-links/[A-Za-z0-9_-]{43}$"));
        });
    }

    [Test, Category("AC16"), Category("TP-051")]
    public async Task Should_Answer410AndStoreNothingMore_When_ALinkIsUsedASecondTime()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        var first = await Api.UploadLinks.SendAsync(link.Url, "first.log", "text/plain", [1], Cancellation);

        var second = await Api.UploadLinks.SendRawAsync(link.Url, "second.log", "text/plain", [2], Cancellation);

        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Gone), second.Content);
        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(second).Type, Is.EqualTo("link-expired"));
            Assert.That(rows.Select(row => row.Id), Is.EqualTo(new[] { first.Id }));
        });
    }

    [Test, Category("AC16"), Category("TP-051")]
    public async Task Should_TakeTheFile_When_TheLinkHasASecondLeft()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        await Seed.UploadLinksExpireAtAsync(World.Company, TargetNow.AddSeconds(1), Cancellation);

        var response = await Api.UploadLinks.SendRawAsync(link.Url, "late.log", "text/plain", [1], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
    }

    [Test, Category("AC16"), Category("TP-051")]
    public async Task Should_Answer410AndStoreNothing_When_TheLinkExpiredASecondAgo()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        await Seed.UploadLinksExpireAtAsync(World.Company, TargetNow.AddSeconds(-1), Cancellation);

        var response = await Api.UploadLinks.SendRawAsync(link.Url, "late.log", "text/plain", [1], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Gone), response.Content);
        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("link-expired"));
            Assert.That(rows, Is.Empty);
        });
    }

    [Test, Category("AC16"), Category("TP-051")]
    public async Task Should_Answer404AndStoreNothing_When_TheSecretIsNotOneThatWasIssued()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        var unknown = link.Url[..^43] + new string('A', 43);

        var response = await Api.UploadLinks.SendRawAsync(unknown, "stray.log", "text/plain", [1], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await MediaRows.AttachmentsAsync(World.Company, Cancellation), Is.Empty);
    }

    [Test, Category("AC16"), Category("TP-051")]
    public async Task Should_Answer403AndLeaveTheLinkUnspent_When_TheIssuerHasLostIssueWrite()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        await Seed.RevokeProjectGrantsAsync(World.Company, World.Member.Id, World.Project, Cancellation);

        var refused = await Api.UploadLinks.SendRawAsync(link.Url, "trace.log", "text/plain", [1], Cancellation);
        var stored = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, World.Member.Id, World.Project, Cancellation);
        var accepted = await Api.UploadLinks.SendRawAsync(link.Url, "trace.log", "text/plain", [1], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            Assert.That(stored, Is.Empty);
            Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.Created), accepted.Content);
        });
    }

    [Test, Category("AC4"), Category("TP-026")]
    public async Task Should_TakeAFileThroughALink_When_ItIsExactly100MB()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed);

        var response = await Api.UploadLinks.SendRawAsync(link.Url, "recording.mp4", "video/mp4", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(ApiClient.Deserialize<Attachment>(response).SizeBytes, Is.EqualTo(104_857_600));
    }

    [Test, Category("AC4"), Category("TP-026")]
    public async Task Should_Answer413AndStoreNothing_When_ALinkSendIsOneByteOver100MB()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed + 1);

        var response = await Api.UploadLinks.SendRawAsync(link.Url, "recording.mp4", "video/mp4", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge), response.Content);
        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.Empty);
            Assert.That(StoredFiles.Of(Suite.App.StorageDirectory, World.Company), Is.Empty);
        });
    }

    [Test, Category("AC16"), Category("TP-051")]
    public async Task Should_LeaveTheLinkUnspent_When_ASendWasRefusedAsTooLarge()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed + 1);
        await Api.UploadLinks.SendRawAsync(link.Url, "recording.mp4", "video/mp4", content, Cancellation);

        var response = await Api.UploadLinks.SendRawAsync(link.Url, "short.mp4", "video/mp4", [1], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
    }

    [Test, Category("AC13"), Category("TP-029")]
    public async Task Should_Answer507AndStoreNothing_When_ALinkSendWouldBreachTheDiskFloor()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var session = fullDisk.SessionFor(
            World.Member, await Identity.PermissionVersionAsync(World.Member.Id, Cancellation), Ids.NewId());
        using var client = fullDisk.NewClient();
        var link = await client.IssueFiles(session).LinkAsync(key, Cancellation);
        var before = fullDisk.StoredFileCount();

        var response = await client.UploadLinks.SendRawAsync(link.Url, "trace.log", "text/plain", [1], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InsufficientStorage), response.Content);
        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("disk-nearly-full"));
            Assert.That(rows, Is.Empty);
            Assert.That(fullDisk.StoredFileCount(), Is.EqualTo(before));
        });
    }

    [Category("AC16"), Category("AC18"), Category("TP-052")]
    [TestCaseSource(typeof(StrangerRows), nameof(StrangerRows.CannotSeeMedia))]
    public async Task Should_Answer404AndIssueNoLink_When_TheCallerCannotSeeTheIssue(Func<MediaWorld, MediaPerson> who)
    {
        var key = await Flow.IssueAsync(World.Member.Session);

        var response = await Api.IssueFiles(who(World).Session).LinkRawAsync(key, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await MediaRows.UploadLinkIdsAsync(World.Company, Cancellation), Is.Empty);
    }

    [Test, Category("AC16"), Category("TP-052")]
    public async Task Should_StoreOnlyTheDigestOfTheSecret_When_ALinkIsIssued()
    {
        var key = await Flow.IssueAsync(World.Member.Session);

        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);

        var hashes = await MediaRows.TokenHashesAsync(World.Company, Cancellation);
        Assert.That(hashes, Is.EqualTo(new[] { SecretMint.HashOf(link.Url[^43..]) }));
    }

    [Test, Category("AC16"), Category("TP-065")]
    public async Task Should_TakeOneFileOnly_When_TwoAreSentToOneLinkAtOnce()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);
        var linkId = (await MediaRows.UploadLinkIdsAsync(World.Company, Cancellation)).Single();
        await using var held = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, linkId, "UPDATE upload_link SET expires_at = expires_at WHERE id = @run", Cancellation);

        var sends = Task.WhenAll(
            Api.UploadLinks.SendRawAsync(link.Url, "one.log", "text/plain", [1], Cancellation),
            Api.UploadLinks.SendRawAsync(link.Url, "two.log", "text/plain", [2], Cancellation));
        await held.AwaitWaitersAsync(2, sends, Cancellation);
        await held.CommitAsync(Cancellation);
        var answers = await sends;

        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                answers.Select(answer => answer.StatusCode), Is.EquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Gone }));
            Assert.That(rows, Has.Count.EqualTo(1));
        });
    }

    [Category("AC16"), Category("TP-066")]
    [TestCase("../../etc/passwd", "passwd")]
    [TestCase("C:\\shots\\screen.png", "screen.png")]
    [TestCase("snímek obrazovky.png", "snímek obrazovky.png")]
    public async Task Should_NameTheDraftByTheLastSegment_When_ItIsSentToALink(string sent, string stored)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);

        var draft = await Api.UploadLinks.SendAsync(link.Url, sent, "image/png", [1], Cancellation);

        Assert.That(draft.Filename, Is.EqualTo(stored));
    }

    [Test, Category("AC16"), Category("TP-066")]
    public async Task Should_KeepANonAsciiName_When_ItIsUploadedAsADraft()
    {
        var draft = await Flow.DraftAsync(World.Member.Session, "snímek obrazovky.png");

        Assert.That(draft.Filename, Is.EqualTo("snímek obrazovky.png"));
    }

    [Test, Category("AC16"), Category("TP-066")]
    public async Task Should_StoreTheGenericType_When_TheSendHasNoContentType()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);

        var draft = await Api.UploadLinks.SendAsync(link.Url, "blob", null, [1], Cancellation);

        Assert.That(draft.ContentType, Is.EqualTo("application/octet-stream"));
    }

    [Test, Category("AC16"), Category("TP-066")]
    public async Task Should_Answer400AndStoreNothing_When_TheSendNamesNoFile()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);

        var response = await Api.UploadLinks.SendRawAsync(link.Url, null, "text/plain", [1], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(await MediaRows.AttachmentsAsync(World.Company, Cancellation), Is.Empty);
    }

    [Test, Category("AC16"), Category("TP-066")]
    public async Task Should_Answer400AndStoreNothing_When_TheFileSentIsEmpty()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var link = await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation);

        var response = await Api.UploadLinks.SendRawAsync(link.Url, "empty.log", "text/plain", [], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(await MediaRows.AttachmentsAsync(World.Company, Cancellation), Is.Empty);
    }
}
