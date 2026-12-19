namespace Tcms.Http.UnitTests;

/// <summary>Ports <c>com.tcms.api.ReleaseSortKeyTest</c>: the padding that makes text collation agree with
/// version order. Ordinal comparison stands in for the collation, as AssertJ's string comparison did.</summary>
[TestFixture]
public sealed class ReleaseSortKeyTests
{
    [Test]
    public void Should_SortTenAfterNine_When_KeyedThoughNotAsRawText()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Compare(ReleaseSortKey.Of("1.10"), ReleaseSortKey.Of("1.9")), Is.Positive);
            Assert.That(Compare("1.10", "1.9"), Is.Negative);
        });
    }

    [TestCase("1.9", "00001.00009.00000.1")]
    [TestCase("1.10", "00001.00010.00000.1")]
    [TestCase("4.3.0", "00004.00003.00000.1")]
    [TestCase("v4.3.0", "00004.00003.00000.1")]
    [TestCase("0.0.1", "00000.00000.00001.1")]
    [TestCase("99999.99999.99999", "99999.99999.99999.1")]
    [TestCase("4", "00004.00000.00000.1")]
    [TestCase("4.3", "00004.00003.00000.1")]
    [TestCase("4.3.0-rc.1", "00004.00003.00000.0-rc.1")]
    [TestCase("4.3.0+build.7", "00004.00003.00000.1+build.7")]
    [TestCase("  4.3.0\n", "00004.00003.00000.1")]
    [TestCase("2026-W31", "02026.00000.00000.0-W31")]
    public void Should_PadEachComponent_When_TheVersionParses(string release, string expected)
    {
        Assert.That(ReleaseSortKey.Of(release), Is.EqualTo(expected));
    }

    [TestCase("4.2.9", "4.3.0-alpha.1")]
    [TestCase("4.3.0-alpha.1", "4.3.0-rc.1")]
    [TestCase("4.3.0-rc.1", "4.3.0-rc.2")]
    [TestCase("4.3.0-rc.2", "4.3.0")]
    [TestCase("4.3.0", "4.3.1")]
    [TestCase("4.3.0-rc.9", "4.3.0+build.7")]
    [TestCase("4.3.0-rc.10", "4.3.0")]
    [TestCase("2026-07-30", "2026-08-01")]
    [TestCase("99999.99999.99999", "nightly")]
    public void Should_SortEarlierFirst_When_BothAreKeyed(string earlier, string later)
    {
        Assert.That(Compare(ReleaseSortKey.Of(earlier), ReleaseSortKey.Of(later)), Is.Negative);
    }

    [Test]
    public void Should_CompareCandidatesAsText_When_BothArePreReleases()
    {
        Assert.That(Compare(ReleaseSortKey.Of("4.3.0-rc.10"), ReleaseSortKey.Of("4.3.0-rc.9")), Is.Negative);
    }

    [TestCase("nightly")]
    [TestCase("1.2 patch set")]
    [TestCase("release candidate")]
    [TestCase("123456.0.0")]
    [TestCase("4.3.0\nhotfix")]
    public void Should_FallBackToItself_When_TheValueIsNotAVersion(string release)
    {
        Assert.That(ReleaseSortKey.Of(release), Is.EqualTo(release));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_HaveNoKey_When_ThereIsNoRelease(string? release)
    {
        Assert.That(ReleaseSortKey.Of(release), Is.Null);
    }

    private static int Compare(string? left, string? right) => string.CompareOrdinal(left, right);
}
