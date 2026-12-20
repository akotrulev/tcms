using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Features;
using ImportInput = Tcms.Repository.Features.ImportInput;

namespace Tcms.Repository.UnitTests.Features;

/// <summary>The request body as it arrives, and the one mapping that is the endpoint's own decision: an absent or unknown mode is a 400, not a default.</summary>
[TestFixture]
public sealed class FeatureImportBodiesTests
{
    private static readonly Guid Suite = Guid.Parse("0193f000-0000-7000-8000-00000000f711");

    private static ImportInput? Read(string json) =>
        ImportInput.From(new PatchBody(JsonDocument.Parse(json).RootElement.Clone()).As<FeatureImportBody>());

    [Test]
    public void Should_ReadBothEnumsAndTheFiles_When_TheBodyIsComplete()
    {
        var input = Read($$"""{"mode":"APPLY","onExisting":"UPDATE","suiteId":"{{Suite}}","files":[{"path":"a.feature","content":"x"}]}""");

        Assert.Multiple(() =>
        {
            Assert.That(input!.Apply, Is.True);
            Assert.That((input.Mode, input.OnExisting, input.SuiteId), Is.EqualTo((FeatureImportRequestMode.APPLY, FeatureImportRequestOnExisting.UPDATE, (Guid?)Suite)));
            Assert.That(input.Files.Single()!.Path, Is.EqualTo("a.feature"));
        });
    }

    [Test]
    public void Should_ReadAPreviewThatSkips_When_ThoseAreTheValues()
    {
        var input = Read("""{"mode":"PREVIEW","onExisting":"SKIP"}""");

        Assert.Multiple(() =>
        {
            Assert.That(input!.Apply, Is.False);
            Assert.That(input.Files, Is.Empty, "no files is the shape check's to refuse, in the service");
        });
    }

    [TestCase("""{}""")]
    [TestCase("""{"mode":"PREVIEW"}""")]
    [TestCase("""{"onExisting":"SKIP"}""")]
    [TestCase("""{"mode":"preview","onExisting":"SKIP"}""")]
    [TestCase("""{"mode":"PREVIEW","onExisting":"REPLACE"}""")]
    [TestCase("""{"mode":"DRY","onExisting":"SKIP"}""")]
    public void Should_ReadNothing_When_EitherEnumIsAbsentOrUnknown(string json)
    {
        Assert.That(Read(json), Is.Null);
    }

    [Test]
    public void Should_ReadNothing_When_ThereIsNoBody()
    {
        Assert.That(ImportInput.From(null), Is.Null);
    }
}
