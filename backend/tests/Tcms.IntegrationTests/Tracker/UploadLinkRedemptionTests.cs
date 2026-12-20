using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RestSharp;
using Tcms.IntegrationTests.Acceptance.Media;
using Tcms.IntegrationTests.Harness;
using Tcms.Tracker.Attachments;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>What an upload link's <c>PUT</c> does that the acceptance tests of plan 035 do not reach.</summary>
[TestFixture]
public sealed class UploadLinkRedemptionTests : MediaTest
{
    [Test]
    public async Task Should_Answer403AndStoreNothing_When_TheIssuerLosesTheirGrantWhileTheSendIsStored()
    {
        var link = await LinkAsync();
        var linkId = (await MediaRows.UploadLinkIdsAsync(World.Company, Cancellation)).Single();
        await using var held = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, linkId, "UPDATE upload_link SET expires_at = expires_at WHERE id = @run", Cancellation);

        var send = Api.UploadLinks.SendRawAsync(link, "trace.log", "text/plain", [1], Cancellation);
        await held.AwaitWaitersAsync(1, send, Cancellation);
        await Seed.RevokeProjectGrantsAsync(World.Company, World.Member.Id, World.Project, Cancellation);
        await held.CommitAsync(Cancellation);
        var response = await send;

        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(rows, Is.Empty);
            Assert.That(StoredFiles.Of(Suite.App.StorageDirectory, World.Company), Is.Empty);
        });
    }

    [TestCase(0L, HttpStatusCode.BadRequest)]
    [TestCase(GeneratedFileStream.LargestAllowed + 1, HttpStatusCode.RequestEntityTooLarge)]
    public async Task Should_JudgeTheSizeByTheBytes_When_TheSendDeclaresNoLength(long length, HttpStatusCode refusal)
    {
        var link = await LinkAsync();
        using var content = new UnsizedStream(new GeneratedFileStream(length));

        var response = await Api.UploadLinks.SendRawAsync(link, "recording.mp4", "video/mp4", content, Cancellation);

        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(refusal), response.Content);
            Assert.That(rows, Is.Empty);
            Assert.That(StoredFiles.Of(Suite.App.StorageDirectory, World.Company), Is.Empty);
        });
    }

    [Test]
    public async Task Should_StoreTheIssuersDraft_When_SomebodyElsesSessionIsSentWithTheFile()
    {
        var link = await LinkAsync();
        using var content = new MemoryStream([1, 2, 3]);
        var request = new RestRequest(new Uri(link).PathAndQuery, Method.Put)
            .Carrying(StreamedContent.Of(content, "text/plain"))
            .AddHeader("X-Filename", "trace.log")
            .AddHeader("Authorization", $"Bearer {World.Colleague.Session}");

        var response = await Api.ExecuteAsync(request, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var row = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Single();
        Assert.That(row.OwnerId, Is.EqualTo(World.Member.Id));
    }

    [TestCase(false, typeof(LinkRedemption.Unknown))]
    [TestCase(true, typeof(LinkRedemption.Expired))]
    public async Task Should_ReadNoneOfTheBody_When_TheLinkTakesNoFile(bool expired, Type refusal)
    {
        var link = await LinkAsync();
        var secret = expired ? link[^43..] : new string('A', 43);
        await Seed.UploadLinksExpireAtAsync(World.Company, TargetNow.AddSeconds(-1), Cancellation);
        using var content = new UnreadableStream();

        var redemption = await Suite.App.Services.GetRequiredService<UploadLinkRedeemer>()
            .RedeemAsync(secret, new SentFile("trace.log", "text/plain", 1, content), Cancellation);

        Assert.That(redemption, Is.TypeOf(refusal));
    }

    private async Task<string> LinkAsync()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        return (await Api.IssueFiles(World.Member.Session).LinkAsync(key, Cancellation)).Url;
    }

    /// <summary>A body whose length cannot be asked, so it is sent with no <c>Content-Length</c>.</summary>
    private sealed class UnsizedStream(Stream inner) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>A body that fails the test if a byte of it is asked for.</summary>
    private sealed class UnreadableStream : MemoryStream
    {
        public override int Read(byte[] buffer, int offset, int count) => throw new InvalidOperationException("The body was read.");

        public override int Read(Span<byte> buffer) => throw new InvalidOperationException("The body was read.");

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The body was read.");

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The body was read.");
    }
}
