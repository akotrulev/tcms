namespace Tcms.Reporting.UnitTests;

/// <summary>
/// The corners of the coverage matrix's reading of a page that no seeded specification reaches; what it computes over a
/// database is proven by the integration suite.
/// </summary>
[TestFixture]
public sealed class CoverageMatrixTests
{
    private static readonly Guid Block = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Case = new("00000000-0000-7000-8000-000000000002");
    private static readonly Guid OtherCase = new("00000000-0000-7000-8000-000000000003");

    private static readonly Dictionary<Guid, IReadOnlyList<Guid>> NothingLinked = [];
    private static readonly Dictionary<Guid, CaseLabel> NoLabels = [];
    private static readonly Dictionary<Guid, LatestResult> NothingRun = [];

    private static BlockRow ListItem(string text) => new(Block, 7, "list", text, null);

    private static IReadOnlyList<string> RowOf(string text) =>
        CoverageMatrix.Read([ListItem(text)], NothingLinked, NoLabels, NothingRun).Sections[1].Table?.Rows[0] ?? [];

    [TestCase("two\n\n words\tapart ", "two words apart")]
    [TestCase("a\u00a0b", "a\u00a0b", Description = "Java's \\s is ASCII: a no-break space stays")]
    [TestCase("  \n ", "(empty block at position 7)")]
    public void Should_PutTheStatementOnOneLine_When_ItsTextHasWhitespace(string text, string cell) =>
        Assert.That(RowOf(text)[0], Is.EqualTo(cell));

    [TestCase(160, 160, 'x')]
    [TestCase(161, 160, '…')]
    public void Should_BoundTheStatement_When_ItIsLong(int length, int printed, char last)
    {
        var cell = RowOf(new string('x', length))[0];

        Assert.Multiple(() =>
        {
            Assert.That(cell, Has.Length.EqualTo(printed));
            Assert.That(cell[^1], Is.EqualTo(last));
        });
    }

    [TestCase("Refunds", null, "Refunds")]
    [TestCase("  Refunds  ", 3, "· · Refunds")]
    [TestCase("Refunds", 0, "Refunds")]
    [TestCase("Refunds", 9, "· · · · · Refunds")]
    [TestCase("   ", 2, "· (untitled heading)")]
    public void Should_CarryTheDepthAsDots_When_LabellingAHeading(string text, int? level, string heading)
    {
        var reading = CoverageMatrix.Read([new BlockRow(Block, 0, "heading", text, level)], NothingLinked, NoLabels, NothingRun);

        Assert.That(reading.Sections[1].Heading, Is.EqualTo(heading));
    }

    [Test]
    public void Should_PrintTheIdAndADash_When_TheCaseIsGoneAndItsResultUntimed()
    {
        var verifying = new Dictionary<Guid, IReadOnlyList<Guid>> { [Block] = [Case] };
        var latest = new Dictionary<Guid, LatestResult> { [Case] = new("PASSED", true, null) };

        var reading = CoverageMatrix.Read([ListItem("Refunds settle.")], verifying, NoLabels, latest);

        Assert.That(
            reading.Sections[1].Table?.Rows[0],
            Is.EqualTo(new[] { "Refunds settle.", "00000000-0000-7000-8000-000000000002", "PASSED", "—" }));
    }

    [Test]
    public void Should_ReadAsVerified_When_OneCasePassesAndAnotherNeverRan()
    {
        var verifying = new Dictionary<Guid, IReadOnlyList<Guid>> { [Block] = [Case, OtherCase] };
        var latest = new Dictionary<Guid, LatestResult> { [Case] = new("PASSED", true, null) };

        var reading = CoverageMatrix.Read([ListItem("Refunds settle.")], verifying, NoLabels, latest);

        Assert.That(reading.Sections[0].Table?.Rows[0], Is.EqualTo(new[] { "Verified", "1", "100.0%" }));
    }

    [Test]
    public void Should_CountNothing_When_ThePageHasNoBlocks()
    {
        var reading = CoverageMatrix.Read([], NothingLinked, NoLabels, NothingRun);

        Assert.Multiple(() =>
        {
            Assert.That(reading.Statements, Is.Zero);
            Assert.That(reading.Sections.Select(section => section.Heading), Is.EqualTo(new[] { "Coverage" }));
        });
    }
}
