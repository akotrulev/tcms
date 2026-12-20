using Tcms.Tracker.Releases;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Releases;

[TestFixture]
public sealed class ReleaseRulesTests
{
    [TestCase(null, "")]
    [TestCase("  2.4  ", "2.4")]
    public void Should_TrimTheVersion_When_ReadingIt(string? sent, string expected)
    {
        Assert.That(ReleaseRules.VersionOf(sent), Is.EqualTo(expected));
    }

    [TestCase(0, "A release needs a version — the string you ship, like 2.4.")]
    [TestCase(41, "A version is at most 40 characters.")]
    public void Should_NameTheVersionField_When_TheVersionCannotBeStored(int length, string expected)
    {
        var refused = ReleaseRules.Refusal(new string('1', length));

        Assert.That(refused?.Errors["version"], Is.EqualTo(new[] { expected }));
    }

    [TestCase(1)]
    [TestCase(40)]
    public void Should_Accept_When_TheVersionFits(int length)
    {
        Assert.That(ReleaseRules.Refusal(new string('1', length)), Is.Null);
    }

    [Test]
    public void Should_BeTaken_When_AnotherReleaseDiffersOnlyInCase()
    {
        Assert.That(ReleaseRules.Taken([(First, "Nightly")], "NIGHTLY", null), Is.True);
    }

    [Test]
    public void Should_NotBeTaken_When_TheOnlyHolderIsTheReleaseItself()
    {
        Assert.That(ReleaseRules.Taken([(First, "Nightly"), (Second, "2.4")], "nightly", First), Is.False);
    }

    [TestCase(null, null)]
    [TestCase("   ", null)]
    [TestCase(" Checkout ", "Checkout")]
    public void Should_StoreNoDescription_When_ItIsBlank(string? sent, string? expected)
    {
        Assert.That(ReleaseRules.BlankToNull(sent), Is.EqualTo(expected));
    }

    [TestCase(14)]
    [TestCase(-12)]
    public void Should_KeepTheDayWritten_When_TheDateCarriesAnOffset(int offsetHours)
    {
        var sent = new DateTimeOffset(2026, 9, 18, 0, 0, 0, TimeSpan.FromHours(offsetHours));

        Assert.That(ReleaseRules.DayOf(sent), Is.EqualTo(new DateOnly(2026, 9, 18)));
    }

    [Test]
    public void Should_HaveNoDay_When_NoDateIsSent()
    {
        Assert.That(ReleaseRules.DayOf(null), Is.Null);
    }

    [TestCase("  2.4  ", 3)]
    [TestCase("1234567890123456789012345678901234567890123", ReleaseRules.MaxVersion)]
    public void Should_TrimAndCut_When_AVersionIsImported(string sent, int length) =>
        Assert.That(ReleaseRules.ImportedVersion(sent), Has.Length.EqualTo(length));

    [TestCase("CUT", "Release 2.4 is cut. Its version and target date are what testers and CI were told, so they no longer change; its description still can.")]
    [TestCase("CLOSED", "Release 2.4 is closed. Its version and target date are what testers and CI were told, so they no longer change; its description still can.")]
    public void Should_SayWhyTheReleaseIsFrozen_When_ItIsPastOpen(string status, string expected) =>
        Assert.That(ReleaseRules.FrozenDetail("2.4", status), Is.EqualTo(expected));
}
