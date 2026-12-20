using Microsoft.AspNetCore.Http;
using Tcms.Storage;
using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.UnitTests.Attachments;

/// <summary>What is downloaded and never rendered, and the headers every file answer carries (plan 035 §2).</summary>
[TestFixture]
public sealed class ContentDispositionTests
{
    [TestCase("text/html", "page.txt")]
    [TestCase("image/svg+xml", "page.txt")]
    [TestCase("application/xml", "page.txt")]
    [TestCase("text/xml", "page.txt")]
    [TestCase("application/xhtml+xml", "page.txt")]
    [TestCase("TEXT/HTML", "page.txt")]
    [TestCase("text/html ; charset=utf-8", "page.txt")]
    [TestCase("text/html;;broken", "page.txt")]
    [TestCase("text/plain", "page.html")]
    [TestCase("text/plain", "page.HTM")]
    [TestCase("image/png", "drawing.svg")]
    [TestCase("text/plain", "data.xml")]
    [TestCase("text/plain", "page.xhtml")]
    public void Should_SendADownload_When_TheTypeOrTheNameCouldRun(string contentType, string filename) =>
        Assert.That(IssueAttachmentEndpoints.DispositionOf(contentType, filename), Is.EqualTo("attachment"));

    [TestCase("image/png", "shot.png")]
    [TestCase("video/mp4", "recording.mp4")]
    [TestCase("application/pdf", "spec.pdf")]
    [TestCase("text/plain", "html")]
    [TestCase("text/plain", "page.html.txt")]
    public void Should_SendItInline_When_NothingAboutItCouldRun(string contentType, string filename) =>
        Assert.That(IssueAttachmentEndpoints.DispositionOf(contentType, filename), Is.EqualTo("inline"));

    [Test]
    public async Task Should_SandboxAndForbidSniffing_When_AFileIsServed()
    {
        var http = new DefaultHttpContext();
        await using var content = new MemoryStream([1, 2, 3]);

        IssueAttachmentEndpoints.Serve(
            http, new IssueFileDownload("page.html", "text/html", new StoredBlob(content, content.Length)));

        Assert.Multiple(() =>
        {
            Assert.That(http.Response.Headers.ContentDisposition.ToString(), Is.EqualTo("attachment; filename=\"page.html\""));
            Assert.That(http.Response.Headers.XContentTypeOptions.ToString(), Is.EqualTo("nosniff"));
            Assert.That(http.Response.Headers.ContentSecurityPolicy.ToString(), Is.EqualTo("sandbox"));
        });
    }
}
