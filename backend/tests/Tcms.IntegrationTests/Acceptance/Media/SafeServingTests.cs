using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// AC5 (ranges and the served type) and AC6 of <c>docs/specs/2026-12-12-media-on-issues-and-comments-design.md</c>: what is
/// downloaded and never rendered, and what a player can seek in (TP-023, TP-024).
/// </summary>
[TestFixture]
public sealed class SafeServingTests : MediaTest
{
    [Category("AC6"), Category("TP-023")]
    [TestCase("page.txt", "text/html")]
    [TestCase("page.txt", "image/svg+xml")]
    [TestCase("page.txt", "application/xml")]
    [TestCase("page.txt", "text/xml")]
    [TestCase("page.txt", "application/xhtml+xml")]
    [TestCase("page.txt", "TEXT/HTML")]
    [TestCase("page.txt", "text/html; charset=utf-8")]
    [TestCase("page.html", "text/plain")]
    [TestCase("page.htm", "text/plain")]
    [TestCase("drawing.svg", "text/plain")]
    [TestCase("data.xml", "text/plain")]
    [TestCase("page.xhtml", "text/plain")]
    [TestCase("DRAWING.SVG", "text/plain")]
    [TestCase("x.svg", "image/png")]
    [TestCase("x.png", "text/html")]
    public async Task Should_ServeItAsADownload_When_ItsTypeOrExtensionCouldRun(string filename, string contentType)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key, filename, contentType);

        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, file.Id, null, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Header(served, "Content-Disposition"), Does.StartWith("attachment"));
            Assert.That(ApiClient.Header(served, "X-Content-Type-Options"), Is.EqualTo("nosniff"));
            Assert.That(ApiClient.Header(served, "Content-Security-Policy"), Is.EqualTo("sandbox"));
        });
    }

    [Category("AC6"), Category("TP-023")]
    [TestCase("shot.png", "image/png")]
    [TestCase("recording.mp4", "video/mp4")]
    [TestCase("spec.pdf", "application/pdf")]
    public async Task Should_ServeItInlineInASandbox_When_ItCannotRun(string filename, string contentType)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key, filename, contentType);

        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, file.Id, null, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Header(served, "Content-Disposition"), Does.StartWith("inline"));
            Assert.That(ApiClient.Header(served, "Content-Type"), Is.EqualTo(contentType));
            Assert.That(ApiClient.Header(served, "X-Content-Type-Options"), Is.EqualTo("nosniff"));
            Assert.That(ApiClient.Header(served, "Content-Security-Policy"), Is.EqualTo("sandbox"));
        });
    }

    [Category("AC5"), Category("TP-024")]
    [TestCase("bytes=0-4", "hello", "bytes 0-4/11")]
    [TestCase("bytes=6-", "world", "bytes 6-10/11")]
    [TestCase("bytes=10-", "d", "bytes 10-10/11")]
    public async Task Should_Answer206WithThoseBytes_When_ARangeIsAsked(string range, string bytes, string contentRange)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key, "recording.mp4", "video/mp4");

        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, file.Id, range, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent), served.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(served), Is.EqualTo(bytes));
            Assert.That(ApiClient.Header(served, "Content-Range"), Is.EqualTo(contentRange));
        });
    }

    [Category("AC5"), Category("TP-024")]
    [TestCase("bytes=11-")]
    [TestCase("bytes=100-200")]
    public async Task Should_Answer416_When_TheRangeStartsPastTheEnd(string range)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key, "recording.mp4", "video/mp4");

        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, file.Id, range, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.RequestedRangeNotSatisfiable), served.Content);
        Assert.That(ApiClient.Header(served, "Content-Range"), Is.EqualTo("bytes */11"));
    }

    [Test, Category("AC5"), Category("TP-024")]
    public async Task Should_ServeTheWholeFileUnderItsType_When_NoRangeIsAsked()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key, "recording.mp4", "video/mp4");

        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, file.Id, null, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(served), Is.EqualTo("hello world"));
            Assert.That(ApiClient.Header(served, "Content-Type"), Is.EqualTo("video/mp4"));
        });
    }

    [Test, Category("AC5"), Category("TP-024")]
    public async Task Should_Answer404_When_TheRowIsThereAndTheBytesAreNot()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key);
        var row = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Single(stored => stored.Id == file.Id);
        Blobs.Delete(row.StorageKey);

        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, file.Id, null, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), served.Content);
    }
}
