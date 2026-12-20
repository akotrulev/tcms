using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.UnitTests.Attachments;

/// <summary>A draft upload with no bytes to store is refused before the service is asked (plan 035 TP-066).</summary>
[TestFixture]
public sealed class UploadRefusalTests
{
    private static Task<IResult> UploadAsync(HttpContext http) =>
        UploadEndpoints.UploadAsync(default, http, null!, CancellationToken.None);

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    [Test]
    public async Task Should_Answer400_When_TheRequestIsNotAForm()
    {
        var http = new DefaultHttpContext { Request = { ContentType = "application/json" } };

        Assert.That(StatusOf(await UploadAsync(http)), Is.EqualTo(400));
    }

    [Test]
    public async Task Should_Answer400_When_TheFileIsEmpty()
    {
        await using var content = new MemoryStream();
        var http = new DefaultHttpContext { Request = { ContentType = "multipart/form-data; boundary=b" } };
        http.Request.Form = new FormCollection(
            new Dictionary<string, StringValues>(), new FormFileCollection { new FormFile(content, 0, 0, "file", "a.txt") });

        Assert.That(StatusOf(await UploadAsync(http)), Is.EqualTo(400));
    }
}
