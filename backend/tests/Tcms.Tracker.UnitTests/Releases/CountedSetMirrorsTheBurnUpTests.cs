namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>
/// Plan 036 D11, as plan 020 D-f required: readiness (<c>Tcms.Tracker.Releases.CountedSet</c>) and burn-up
/// (<c>Tcms.Reporting.Analytics.DeliveryFacts</c>) count the same issues from one predicate text. Neither module may reference the
/// other, so the text is written twice, and a copy that may drift would be two counted sets.
/// </summary>
[TestFixture]
public sealed class CountedSetMirrorsTheBurnUpTests
{
    private const string Begin = "// ---- BEGIN SHARED COUNTED SET ----";

    private const string End = "// ---- END SHARED COUNTED SET ----";

    private static string[] Lines(string module, string file) =>
        File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "repo", module, file)).Split('\n');

    private static string[] Readiness => Lines("Tcms.Tracker", "CountedSet.cs");

    private static string[] BurnUp => Lines("Tcms.Reporting", "DeliveryFacts.cs");

    private static string[] Region(string[] lines)
    {
        var from = Array.FindIndex(lines, line => line.Contains(Begin, StringComparison.Ordinal));
        var to = Array.FindIndex(lines, line => line.Contains(End, StringComparison.Ordinal));
        Assert.That((from >= 0, to > from), Is.EqualTo((true, true)), "a removed marker is a removed check");
        return lines[(from + 1)..to];
    }

    [Test]
    public void Should_BeByteIdentical_When_TheTwoMarkedRegionsAreRead() =>
        Assert.That(string.Join('\n', Region(Readiness)), Is.EqualTo(string.Join('\n', Region(BurnUp))));

    [Test]
    public void Should_HoldTheCountedSet_When_TheRegionIsRead()
    {
        var region = string.Join('\n', Region(Readiness));

        Assert.Multiple(() =>
        {
            Assert.That(region, Does.Contain("c.release_id = @release"), "the release's own issues");
            Assert.That(region, Does.Contain("NOT c.is_epic"), "no epic");
            Assert.That(region, Does.Contain("c.deleted_at IS NULL"), "no deleted issue");
            Assert.That(region, Does.Contain("p.release_id = c.release_id").And.Contain("p.id IS NULL"), "no child beside its parent");
        });
    }
}
