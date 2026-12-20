using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Attachments;
using Tcms.Http;

namespace Tcms.Documentation.UnitTests.Artifacts;

/// <summary>The two multipart endpoints up to their service: what is refused before the gate, and where the parts are read from.</summary>
[TestFixture]
public sealed class UploadTransportTests
{
    private const string Description = """{"scope":"PROJECT","category":"Compliance","title":"Guide"}""";

    [Test]
    public async Task Should_AnswerTheArtifact413_When_TheBodyIsOverTheLimit()
    {
        var answer = await RegisterAsync(OverTheLimit());

        Assert.Multiple(() =>
        {
            Assert.That((answer.Problem.Status, answer.Problem.Title), Is.EqualTo((413, "File too large")));
            Assert.That(answer.Problem.Detail, Does.StartWith("Artifacts are limited to 100 MB."));
        });
    }

    [Test]
    public async Task Should_AnswerThePages413_When_TheBodyIsOverTheLimit()
    {
        var answer = await AttachAsync(OverTheLimit());

        Assert.That(
            (answer.Problem.Status, answer.Problem.Detail), Is.EqualTo((413, "Attachments are limited to 100 MB. Attach a smaller file.")));
    }

    [Test]
    public async Task Should_AskForTheDetails_When_TheRequestIsNoForm()
    {
        var answer = await RegisterAsync(new DefaultHttpContext());

        Assert.That((answer.Problem.Status, answer.Problem.Errors!.Keys.Single()), Is.EqualTo((400, "artifact")));
    }

    [TestCase("")]
    [TestCase("{")]
    [TestCase("null")]
    public async Task Should_AskForTheDetails_When_ThePartIsNotARegistration(string part)
    {
        var answer = await RegisterAsync(With(new Dictionary<string, StringValues> { ["artifact"] = part }, []));

        Assert.That(answer.Problem.Errors!.Keys.Single(), Is.EqualTo("artifact"));
    }

    [Test]
    public async Task Should_AskForAFile_When_OnlyTheDetailsCame()
    {
        var answer = await RegisterAsync(With(new Dictionary<string, StringValues> { ["artifact"] = Description }, []));

        Assert.That(answer.Problem.Errors!.Keys.Single(), Is.EqualTo("file"));
    }

    [Test]
    public async Task Should_AskForAFile_When_ThePagesFormHasNone()
    {
        var answer = await AttachAsync(With([], []));

        Assert.That((answer.Problem.Status, answer.Problem.Errors!.Keys.Single()), Is.EqualTo((400, "file")));
    }

    [Test]
    public async Task Should_ReadTheDetails_When_ThePartHasNoFilename()
    {
        var body = await ArtifactFileEndpoints.DescriptionOfAsync(
            new FormCollection(new Dictionary<string, StringValues> { ["artifact"] = Description }), CancellationToken.None);

        Assert.That((body?.Title, body?.Scope), Is.EqualTo(("Guide", "PROJECT")));
    }

    [Test]
    public async Task Should_ReadTheDetails_When_ThePartIsABlob()
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(Description));
        var files = new FormFileCollection { new FormFile(content, 0, content.Length, "artifact", "blob") };

        var body = await ArtifactFileEndpoints.DescriptionOfAsync(new FormCollection([], files), CancellationToken.None);

        Assert.That(body?.Category, Is.EqualTo("Compliance"));
    }

    private static DefaultHttpContext With(Dictionary<string, StringValues> fields, FormFileCollection files)
    {
        var http = new DefaultHttpContext();
        http.Request.ContentType = "multipart/form-data; boundary=x";
        http.Features.Set<IFormFeature>(new FormFeature(new FormCollection(fields, files)));
        return http;
    }

    /// <summary>A form whose one section is over the reader's limit: reading it throws what the framework throws.</summary>
    private static DefaultHttpContext OverTheLimit()
    {
        var http = new DefaultHttpContext();
        http.Request.ContentType = "multipart/form-data; boundary=x";
        http.Request.Body = new MemoryStream(Encoding.ASCII.GetBytes(
            "--x\r\nContent-Disposition: form-data; name=\"file\"; filename=\"big.bin\"\r\n\r\n0123456789\r\n--x--\r\n"));
        http.Features.Set<IFormFeature>(new FormFeature(http.Request, new FormOptions { MultipartBodyLengthLimit = 4 }));
        return http;
    }

    private static async Task<ProblemResult> RegisterAsync(HttpContext http)
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        return (ProblemResult)await ArtifactFileEndpoints.RegisterAsync(
            ArtifactRows.Project, http, scope.ServiceProvider.GetRequiredService<ArtifactWriteService>(), CancellationToken.None);
    }

    private static async Task<ProblemResult> AttachAsync(HttpContext http)
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        return (ProblemResult)await DocPageAttachmentEndpoints.AttachAsync(
            ArtifactRows.Project, ArtifactRows.Id, http,
            scope.ServiceProvider.GetRequiredService<DocPageAttachmentService>(), CancellationToken.None);
    }
}
