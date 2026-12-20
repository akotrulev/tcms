using Tcms.Http;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>
/// That <c>release.sort_key</c> orders releases the way a person reads version numbers, where text collation puts <c>1.10</c>
/// before <c>1.9</c> and fails silently. Ports the Java <c>tracker.release.ReleaseSortOrderTest</c> (plan 030 B6).
/// </summary>
[TestFixture]
public sealed class ReleaseSortOrderTests
{
    [Test]
    public void Should_SortOneTenAfterOneNine_When_ComparedByKeyAndNotByText()
    {
        Assert.Multiple(() =>
        {
            Assert.That(string.CompareOrdinal(ReleaseSortKey.Of("1.10"), ReleaseSortKey.Of("1.9")), Is.Positive);
            Assert.That(string.CompareOrdinal("1.10", "1.9"), Is.Negative);
        });
    }

    [Test]
    public void Should_SortACandidateFirst_When_ItPrecedesItsRelease()
    {
        Assert.That(string.CompareOrdinal(ReleaseSortKey.Of("4.3.0-rc.1"), ReleaseSortKey.Of("4.3.0")), Is.Negative);
    }

    [Test]
    public void Should_ComeOutInVersionOrder_When_AFullListIsSortedByKey()
    {
        string[] versions = ["2.10", "1.9", "4.3.0", "2.2", "1.10", "4.3.0-rc.1"];

        var ordered = versions.OrderBy(version => ReleaseSortKey.Of(version), StringComparer.Ordinal);

        Assert.That(ordered, Is.EqualTo(new[] { "1.9", "1.10", "2.2", "2.10", "4.3.0-rc.1", "4.3.0" }));
    }

    [Test]
    public void Should_KeepANamedBuildAndSortItAfterTheNumbers_When_ItIsNotAVersion()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ReleaseSortKey.Of("nightly"), Is.EqualTo("nightly"));
            Assert.That(
                string.CompareOrdinal(ReleaseSortKey.Of("99999.99999.99999"), ReleaseSortKey.Of("nightly")), Is.Negative);
        });
    }
}
