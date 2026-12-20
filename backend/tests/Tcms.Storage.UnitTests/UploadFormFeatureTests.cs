using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.WebUtilities;

namespace Tcms.Storage.UnitTests;

/// <summary>The multipart form of an upload: a quote in a filename, the limits, and a body that is not a form.</summary>
[TestFixture]
public sealed class UploadFormFeatureTests
{
    private const string ContentType = "multipart/form-data; boundary=x";

    [TestCase("filename=\"q\"uote.txt\"", "q\"uote.txt")]
    [TestCase("filename=\"q\\\"uote.txt\"", "q\"uote.txt")]
    [TestCase("filename=\"a;b.txt\"", "a;b.txt")]
    [TestCase("filename=\"q\\\"; b.txt\"", "q\"; b.txt")]
    [TestCase("filename=\"C:\\dir\\file.txt\"", "C:\\dir\\file.txt")]
    [TestCase("filename=\"%22.txt\"", "%22.txt")]
    [TestCase("filename=plain.txt", "plain.txt")]
    [TestCase("filename=\"Überblick.txt\"", "Überblick.txt")]
    [TestCase("filename=\"\"", "")]
    [TestCase("filename=\"a.txt\"; filename*=UTF-8''%C3%9C.txt", "Ü.txt")]
    public async Task Should_ReadTheNameAsSent_When_AFileIsNamed(string parameter, string expected)
    {
        var form = await Read(Part($"form-data; name=\"file\"; {parameter}", "hello"));

        Assert.That(form.Files.GetFile("file")?.FileName, Is.EqualTo(expected));
    }

    [Test]
    public async Task Should_KeepTheBytesAndTheType_When_AFileAndAFieldArrive()
    {
        var form = await Read(
            "--x\r\nContent-Disposition: form-data; name=\"caption\"\r\n\r\nthe login page\r\n"
            + "--x\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.png\"\r\nContent-Type: image/png\r\n\r\nhello\r\n--x--\r\n");
        using var reader = new StreamReader(form.Files[0].OpenReadStream());
        var bytes = await reader.ReadToEndAsync();

        Assert.Multiple(() =>
        {
            Assert.That(form["caption"].ToString(), Is.EqualTo("the login page"));
            Assert.That(form.Files[0].ContentType, Is.EqualTo("image/png"));
            Assert.That(bytes, Is.EqualTo("hello"));
        });
    }

    [TestCase(1_048_576, false)]
    [TestCase(1_048_577, true)]
    public async Task Should_BufferTheFileOnDisk_When_ItPassesTheMemoryThreshold(int size, bool onDisk)
    {
        var response = new RecordingResponse();
        var http = Request(Part("form-data; name=\"file\"; filename=\"a.bin\"", new string('a', size)), ContentType);
        http.Features.Set<IHttpResponseFeature>(response);

        var form = await new UploadFormFeature(http.Request, 2_000_000).ReadFormAsync(CancellationToken.None);

        var buffered = (FileBufferingReadStream)response.Disposables.Single();
        var file = buffered.TempFileName;
        await buffered.DisposeAsync();
        Assert.Multiple(() =>
        {
            Assert.That(form.Files[0].Length, Is.EqualTo(size));
            Assert.That(file is not null, Is.EqualTo(onDisk));
            Assert.That(File.Exists(file), Is.False, "the temporary file goes when the stream is disposed");
        });
    }

    [Test]
    public async Task Should_KeepTheField_When_ItIsExactlyTheMemoryThreshold()
    {
        var form = await Read(Part("form-data; name=\"caption\"", new string('a', 1_048_576)), partLimit: 2_000_000);

        Assert.That(form["caption"].ToString(), Has.Length.EqualTo(1_048_576));
    }

    [Test]
    public void Should_RefuseTheField_When_ItPassesTheMemoryThreshold() =>
        Assert.ThrowsAsync<InvalidDataException>(() => Read(Part("form-data; name=\"caption\"", new string('a', 1_048_577)), partLimit: 2_000_000));

    [Test]
    public void Should_RefuseThePartAsTooLarge_When_ItPassesTheLimit() =>
        Assert.ThrowsAsync<InvalidDataException>(() => Read(Part("form-data; name=\"file\"; filename=\"a.txt\"", "hello"), partLimit: 4));

    [Test]
    public void Should_RefuseTheForm_When_ItHoldsMorePartsThanTheCeiling() =>
        Assert.ThrowsAsync<InvalidDataException>(() => Read(
            string.Concat(Enumerable.Repeat("--x\r\nContent-Disposition: form-data; name=\"a\"\r\n\r\n1\r\n", 1025)) + "--x--\r\n"));

    [TestCase("attachment; name=\"file\"")]
    [TestCase("form-data; name=\"file\"; filename=\"unclosed")]
    [TestCase("")]
    public void Should_Answer400_When_APartsDispositionCannotBeRead(string disposition) =>
        Assert.That(
            Assert.ThrowsAsync<BadHttpRequestException>(() => Read(Part(disposition, "hello")))!.StatusCode,
            Is.EqualTo(StatusCodes.Status400BadRequest));

    [TestCase("multipart/form-data")]
    [TestCase("multipart/form-data; boundary=\"\"")]
    public void Should_Answer400_When_TheFormHasNoBoundary(string contentType) =>
        Assert.ThrowsAsync<BadHttpRequestException>(() => Read(string.Empty, contentType: contentType));

    [Test]
    public async Task Should_ReadTheBodyOnce_When_TheFormIsAskedForTwice()
    {
        var feature = Feature(Part("form-data; name=\"file\"; filename=\"a.txt\"", "hello"), ContentType, 1024);

        var first = await feature.ReadFormAsync(CancellationToken.None);

        Assert.That(await feature.ReadFormAsync(CancellationToken.None), Is.SameAs(first));
    }

    [Test]
    public void Should_RefuseASynchronousRead_When_Asked() =>
        Assert.Throws<NotSupportedException>(() => Feature(string.Empty, ContentType, 1).ReadForm());

    [TestCase(ContentType, "q\"uote.txt")]
    [TestCase("Multipart/Form-Data; boundary=x", "q\"uote.txt")]
    public async Task Should_ReadTheFormThisWay_When_AnUploadEndpointIsSentAForm(string contentType, string expected)
    {
        var http = Request(Part("form-data; name=\"file\"; filename=\"q\"uote.txt\"", "hello"), contentType);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton<IDiskSpace>(new FakeDisk(100, () => 100));
        var app = builder.Build();
        string? read = null;
        app.MapPost("/upload", async (HttpContext context) =>
            read = (await context.Request.ReadFormAsync(context.RequestAborted)).Files[0].FileName).WithUploadLimits(new StorageOptions());
        http.RequestServices = app.Services;

        await ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).Single().RequestDelegate!(http);

        Assert.That(read, Is.EqualTo(expected));
    }

    [TestCase("application/x-www-form-urlencoded")]
    [TestCase("application/json")]
    [TestCase(null)]
    public void Should_LeaveTheFrameworksReader_When_TheBodyIsNotMultipart(string? contentType) =>
        Assert.That(UploadFormFeature.Reads(Request(string.Empty, contentType).Request), Is.False);

    private sealed class RecordingResponse : HttpResponseFeature
    {
        public List<object> Disposables { get; } = [];

        public override void OnCompleted(Func<object, Task> callback, object state) => Disposables.Add(state);
    }

    private static string Part(string disposition, string body) =>
        $"--x\r\nContent-Disposition: {disposition}\r\n\r\n{body}\r\n--x--\r\n";

    private static DefaultHttpContext Request(string body, string? contentType)
    {
        var http = new DefaultHttpContext();
        http.Request.ContentType = contentType;
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return http;
    }

    private static UploadFormFeature Feature(string body, string contentType, long partLimit) =>
        new(Request(body, contentType).Request, partLimit);

    private static Task<IFormCollection> Read(string body, long partLimit = 1024, string contentType = ContentType) =>
        Feature(body, contentType, partLimit).ReadFormAsync(CancellationToken.None);
}
