using Microsoft.AspNetCore.Http;
using Tcms.Repository.Attachments;
using Tcms.Storage;

namespace Tcms.Repository.UnitTests.Attachments;

/// <summary>
/// A case attachment's response. Kestrel refuses a header outside ASCII with a 500 and <c>TestServer</c> does not check, so this is where the
/// header is held to ASCII (plan 033 W1-01).
/// </summary>
[TestFixture]
public sealed class AttachmentDownloadTests
{
    [TestCase("screenshot Überblick.txt")]
    [TestCase("отчёт.txt")]
    [TestCase("café.txt")]
    public void Should_WriteAnAsciiHeader_When_TheNameIsNotAscii(string filename)
    {
        var header = Served(filename, "text/plain").Response.Headers.ContentDisposition.ToString();

        Assert.That(header, Does.Match("^[ -~]+$").And.Contains("filename*=UTF-8''"));
    }

    [Test]
    public void Should_ServeInline_When_TheNameIsAscii() =>
        Assert.That(Served("steps.txt", "text/plain").Response.Headers.ContentDisposition.ToString(), Is.EqualTo("inline; filename=\"steps.txt\""));

    [Test]
    public void Should_SayHowLongTheFileIs_When_ItIsServed() => Assert.That(Served("steps.txt", "text/plain").Response.ContentLength, Is.EqualTo(5));

    private static DefaultHttpContext Served(string filename, string contentType)
    {
        var http = new DefaultHttpContext();
        CaseAttachmentEndpoints.Serve(http, new AttachmentDownload(filename, contentType, new StoredBlob(new MemoryStream("hello"u8.ToArray()), 5)));
        return http;
    }
}
