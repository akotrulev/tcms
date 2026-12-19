using Tcms.Documentation.Pages;

namespace Tcms.Documentation.UnitTests.Pages;

/// <summary>Whether a rewrite changes what a block's column holds.</summary>
[TestFixture]
public sealed class BlockContentTests
{
    private const string AsPostgresReturnsIt = """{"text": "Body", "level": 2}""";

    [Test]
    public void Should_KeepTheStoredText_When_OnlyItsSpacingDiffers() =>
        Assert.That(Content("Body", level: 2).Over(AsPostgresReturnsIt), Is.EqualTo(AsPostgresReturnsIt));

    [TestCase("Edited", 2, """{"text":"Edited","level":2}""")]
    [TestCase("Body", null, """{"text":"Body"}""")]
    public void Should_WriteTheNewContent_When_AMemberChanges(string text, int? level, string written) =>
        Assert.That(Content(text, level).Over(AsPostgresReturnsIt), Is.EqualTo(written));

    private static BlockContent Content(string text, int? level) => new(text, level, Rows: null, AttachmentId: null);
}
