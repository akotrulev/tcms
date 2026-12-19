using System.Globalization;
using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>Which neighbour a placement names, and the rank that lands beside it.</summary>
[TestFixture]
public sealed class RankRulesTests
{
    [TestCase("ACME-2", "ACME-3", "afterKey")]
    [TestCase(null, null, "afterKey")]
    [TestCase(" ", "", "afterKey")]
    [TestCase("ACME-1", null, "afterKey")]
    [TestCase(null, "ACME-1", "beforeKey")]
    public void Should_RefuseTheRequest_When_ItNamesNoOneNeighbour(string? afterKey, string? beforeKey, string field)
    {
        var (neighbour, refusal) = RankRules.Read("ACME-1", new RankInput(afterKey, beforeKey));

        Assert.Multiple(() =>
        {
            Assert.That(neighbour, Is.Null);
            Assert.That(refusal?.Errors.Keys, Is.EqualTo(new[] { field }));
        });
    }

    [TestCase("ACME-2", null, "ACME-2", true)]
    [TestCase(null, "ACME-3", "ACME-3", false)]
    [TestCase("", "ACME-3", "ACME-3", false)]
    public void Should_ReadTheSideOfTheOneNeighbourNamed(string? afterKey, string? beforeKey, string key, bool placeAfter)
    {
        var (neighbour, refusal) = RankRules.Read("ACME-1", new RankInput(afterKey, beforeKey));

        Assert.Multiple(() =>
        {
            Assert.That(neighbour, Is.EqualTo(new RankNeighbour(key, placeAfter)));
            Assert.That(refusal, Is.Null);
        });
    }

    [Test]
    public void Should_NameTheFieldThatNamedAnUnknownOrForeignNeighbour()
    {
        var neighbour = new RankNeighbour("OTHER-1", false);

        Assert.Multiple(() =>
        {
            Assert.That(RankRules.Unknown(neighbour).Errors.Keys, Is.EqualTo(new[] { "beforeKey" }));
            Assert.That(RankRules.OtherProject(neighbour).Errors.Keys, Is.EqualTo(new[] { "beforeKey" }));
        });
    }

    [TestCase(null, null, "1024")]
    [TestCase(null, "1536.5", "512.5")]
    [TestCase("2048", null, "3072")]
    [TestCase("1024", "3072", "2048")]
    [TestCase("1024", "2048", "1536")]
    [TestCase("1.000000000001", "1.000000000002", "1.0000000000015")]
    public void Should_LandBetweenTheTwoRanks(string? lower, string? upper, string expected)
    {
        var rank = RankRules.Midpoint(Read(lower), Read(upper));

        Assert.That(rank.ToString(CultureInfo.InvariantCulture), Is.EqualTo(expected));
    }

    [Test]
    public void Should_DropTrailingZerosSoTheScaleSaysThePrecisionUsed()
    {
        var rank = RankRules.Midpoint(1024.000000000000000m, 3072.000000000000000m);

        Assert.That(rank.Scale, Is.Zero);
    }

    private static decimal? Read(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);
}
