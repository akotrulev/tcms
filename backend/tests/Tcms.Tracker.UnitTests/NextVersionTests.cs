using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests;

/// <summary>Plan 036 AC12 and TP-082/083: the version proposed after one, over a stack's taken versions.</summary>
[TestFixture]
public sealed class NextVersionTests
{
    [TestCase("2.4.0", "2.5.0")]
    [TestCase("v3.0", "v3.1")]
    [TestCase("V3.0", "V3.1")]
    [TestCase("2.4.1-rc.1", "2.5.0")]
    [TestCase("2.4.1+build.7", "2.5.0")]
    [TestCase("2.4.1-rc.1+build.7", "2.5.0")]
    [TestCase("7", "8")]
    [TestCase("nightly", "nightly-next")]
    public void Should_ProposeTheNextVersion_When_NothingIsTaken(string previous, string expected) =>
        Assert.That(NextVersion.After(previous, []), Is.EqualTo(expected));

    [TestCase("1.2.3.4", "1.3.0.0")]
    [TestCase("1.2", "1.3")]
    [TestCase("v1.0", "v1.1")]
    [TestCase("1.9", "1.10")]
    [TestCase("01.02.03", "01.3.0")]
    public void Should_KeepThePrefixAndSegmentCount_When_ItBumpsTheMinor(string previous, string expected) =>
        Assert.That(NextVersion.Once(previous), Is.EqualTo(expected));

    [Test]
    public void Should_BumpAgain_When_TheResultIsTaken() =>
        Assert.That(NextVersion.After("2.4.0", ["2.5.0", "2.6.0"]), Is.EqualTo("2.7.0"));

    [Test]
    public void Should_MatchTakenVersionsInAnyCase_When_ItSkips() =>
        Assert.That(NextVersion.After("v3.0", ["V3.1"]), Is.EqualTo("v3.2"));

    [Test]
    public void Should_BumpTheFallbackAgain_When_ItIsTaken() =>
        Assert.That(NextVersion.After("nightly", ["nightly-next"]), Is.EqualTo("nightly-next-next"));

    [Test]
    public void Should_IgnoreVersionsLowerThanTheResult_When_ItIsFree() =>
        Assert.That(NextVersion.After("2.4.0", ["2.3.0", "1.0.0"]), Is.EqualTo("2.5.0"));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_OpenTheFirstVersion_When_ThereIsNoPrevious(string? previous) =>
        Assert.That(NextVersion.After(previous, []), Is.EqualTo("1.0.0"));

    [TestCase("v", "v-next")]
    [TestCase("1.", "1.-next")]
    [TestCase(".1", ".1-next")]
    [TestCase("1.2.x", "1.2.x-next")]
    [TestCase("1.99999999999.0", "1.99999999999.0-next")]
    [TestCase("99999999999", "99999999999-next")]
    [TestCase("1.2147483647", "1.2147483647-next")]
    public void Should_FallBackToNext_When_TheVersionIsNotDottedNumbers(string previous, string expected) =>
        Assert.That(NextVersion.Once(previous), Is.EqualTo(expected));

    [Test]
    public void Should_Throw_When_TheTakenSetIsMissing() =>
        Assert.Throws<ArgumentNullException>(() => NextVersion.After("1.0", null!));
}
