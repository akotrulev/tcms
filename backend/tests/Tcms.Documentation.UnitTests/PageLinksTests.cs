namespace Tcms.Documentation.UnitTests;

/// <summary>The bullets and the coverage marker <see cref="PageLinks"/> makes of a page's links.</summary>
[TestFixture]
public sealed class PageLinksTests
{
    [Test]
    public void Should_CountEachVerifyingCaseOnce_When_ResultsAreMixed()
    {
        var links = Assemble([Link(11), Link(11), Link(12), Link(13)], passed: 11, failed: 12);

        var marker = links.MarkerOf(Id(1))!;

        Assert.Multiple(() =>
        {
            Assert.That(marker.LinkedCases, Is.EqualTo(3));
            Assert.That((marker.Passed, marker.Failed, marker.NotRun), Is.EqualTo((1, 1, 1)));
            Assert.That(marker.CaseKeys, Is.EqualTo(new[] { "C-11", "C-12", "C-13" }));
        });
    }

    [TestCase("TEST_CASE", "REFERENCES")]
    [TestCase("SUITE", "VERIFIES")]
    [TestCase("ISSUE", "DERIVED_FROM")]
    public void Should_ServeABulletAndNoMarker_When_TheLinkIsNotAVerifyingCase(string sourceType, string relationship)
    {
        var links = Assemble([Link(11, sourceType, relationship)], passed: 11);

        Assert.Multiple(() =>
        {
            Assert.That(links.Of(Id(1)).Select(link => link.SourceKey), Is.EqualTo(new[] { "C-11" }));
            Assert.That(links.MarkerOf(Id(1)), Is.Null);
        });
    }

    [Test]
    public void Should_LeaveTheLinkOut_When_ItsSourceDoesNotResolve()
    {
        var links = Assemble([Link(99)]);

        Assert.Multiple(() =>
        {
            Assert.That(links.Of(Id(1)), Is.Empty);
            Assert.That(links.MarkerOf(Id(1)), Is.Null);
        });
    }

    [Test]
    public void Should_HaveNothing_When_ThePageHasNoLink() => Assert.That(PageLinks.None.Of(Id(1)), Is.Empty);

    private static Guid Id(int number) => Pages.PageBodies.Id(number);

    private static BlockLinkRow Link(int source, string sourceType = "TEST_CASE", string relationship = "VERIFIES") =>
        new(Id(100 + source), Id(1), sourceType, Id(source), relationship);

    private static PageLinks Assemble(BlockLinkRow[] rows, int? passed = null, int? failed = null)
    {
        var sources = new[] { 11, 12, 13 }.ToDictionary(Id, number => new CatalogueRef(Id(number), $"C-{number}", "Title"));
        var kinds = new[] { (Case: passed, Kind: "PASSED"), (Case: failed, Kind: "FAILED") }
            .Where(result => result.Case is not null)
            .ToDictionary(result => Id(result.Case.GetValueOrDefault()), result => result.Kind);
        return PageLinks.Assemble(rows, sources, kinds);
    }
}
