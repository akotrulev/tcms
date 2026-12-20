using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;
using NSubstitute;
using Tcms.Execution.Attachments;
using Tcms.Http;

namespace Tcms.Execution.UnitTests.Attachments;

/// <summary>
/// What the attach endpoint refuses while it reads the form, before any service is reached (hence the null one), and how a
/// refused write is answered.
/// </summary>
[TestFixture]
public sealed class EvidenceUploadRefusalTests
{
    private const string Multipart = "multipart/form-data; boundary=x";

    private static async Task<ProblemResult> AttachAsync(HttpContext http) =>
        (ProblemResult)await EvidenceEndpoints.AttachAsync(
            Guid.Empty, Guid.Empty, Guid.Empty, http, null!, CancellationToken.None);

    private static DefaultHttpContext Form(Dictionary<string, StringValues> fields, params IFormFile[] files)
    {
        var parts = new FormFileCollection();
        parts.AddRange(files);
        var http = new DefaultHttpContext();
        http.Request.ContentType = Multipart;
        http.Request.Form = new FormCollection(fields, parts);
        return http;
    }

    private static FormFile File(int length) => new(new MemoryStream(new byte[length]), 0, length, "file", "shot.png");

    [Test]
    public async Task Should_AnswerTheSmallerFileSentence_When_TheFormIsOverItsLimit()
    {
        var feature = Substitute.For<IFormFeature>();
        feature.HasFormContentType.Returns(true);
        feature.ReadFormAsync(Arg.Any<CancellationToken>())
            .Returns<Task<IFormCollection>>(_ => throw new InvalidDataException("Multipart body length limit exceeded."));
        var http = new DefaultHttpContext();
        http.Features.Set(feature);

        var refused = await AttachAsync(http);

        Assert.Multiple(() =>
        {
            Assert.That(refused.Problem.Status, Is.EqualTo(413));
            Assert.That(refused.Problem.Detail, Is.EqualTo("Evidence files are limited to 100 MB. Attach a smaller file."));
        });
    }

    [Test]
    public async Task Should_AskForAFile_When_TheBodyIsNotAForm()
    {
        var refused = await AttachAsync(new DefaultHttpContext());

        Assert.That(refused.Problem.Errors!.Keys, Is.EqualTo(new[] { "file" }));
    }

    [Test]
    public async Task Should_AskForAFile_When_TheFilePartIsMissingOrEmpty()
    {
        var missing = await AttachAsync(Form([]));
        var empty = await AttachAsync(Form([], File(0)));

        Assert.Multiple(() =>
        {
            Assert.That(missing.Problem.Errors!.Keys, Is.EqualTo(new[] { "file" }));
            Assert.That(empty.Problem.Errors!.Keys, Is.EqualTo(new[] { "file" }));
        });
    }

    [Test]
    public async Task Should_AnswerOnStepId_When_ItIsNotAnId()
    {
        var refused = await AttachAsync(Form(new Dictionary<string, StringValues> { ["stepId"] = "first" }, File(1)));

        Assert.That(refused.Problem.Errors!.Keys, Is.EqualTo(new[] { "stepId" }));
    }

    [Test]
    public void Should_AnswerEachRefusalWithItsStatus_When_AWriteIsRefused()
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["stepId"] = ["no"] };

        Assert.Multiple(() =>
        {
            Assert.That(Status(EvidenceEndpoints.Refusal(new EvidenceWrite.NotFound())), Is.EqualTo(404));
            Assert.That(Status(EvidenceEndpoints.Refusal(new EvidenceWrite.Invalid(errors))), Is.EqualTo(400));
            Assert.That(Status(EvidenceEndpoints.Refusal(new EvidenceWrite.RunClosed())), Is.EqualTo(409));
            Assert.That(() => EvidenceEndpoints.Refusal(new EvidenceWrite.Deleted()), Throws.InvalidOperationException);
        });
    }

    [Test]
    public void Should_KeepTheJavasForm_When_TheFilenameIsAscii() =>
        Assert.That(EvidenceEndpoints.Disposition("a \"b\".png"), Is.EqualTo("inline; filename=\"a _b_.png\""));

    [TestCase("Screenshot 10.00\u202fAM.png")]
    [TestCase("\u00e9cran.png")]
    [TestCase("tab\there.txt")]
    public void Should_SendOnlyAscii_When_TheFilenameIsNot(string filename)
    {
        var header = EvidenceEndpoints.Disposition(filename);

        Assert.Multiple(() =>
        {
            // Anything else is a 500 on Kestrel, which TestServer does not show.
            Assert.That(header.All(character => character is >= ' ' and <= '~'), Is.True, header);
            Assert.That(header, Does.StartWith("inline").And.Contain("filename*=UTF-8''"));
        });
    }

    [TestCase("text/plain", "text/plain")]
    [TestCase("not a type", "application/octet-stream")]
    [TestCase("text/plain; name=\"\u00e9\"", "application/octet-stream")]
    public void Should_ServeAParseableAsciiType_When_TheBytesAreSent(string stored, string served) =>
        Assert.That(EvidenceEndpoints.ServedType(stored), Is.EqualTo(served));

    private static int? Status(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;
}
