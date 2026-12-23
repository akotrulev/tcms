using System.Globalization;
using Tcms.Work.Home;

namespace Tcms.Work.UnitTests.Home;

/// <summary>What a digest may say (plan 049 AC22).</summary>
[TestFixture]
public sealed class DigestRulesTests
{
    private static readonly DateTimeOffset Now = Utc("2026-12-16T09:00:00Z");
    private static readonly DateTimeOffset Start = Utc("2026-12-16T00:00:00Z");

    [Test]
    public void Should_KeepTheTrimmedTextAndThePeriodInUtc_When_TheDigestMayBeStored()
    {
        var read = DigestRules.TryRead(
            new DigestBody("  HM-1 was finished.\n", Utc("2026-12-16T02:00:00+02:00"), Now), Now, out var digest, out _);

        Assert.That(read, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(digest, Is.EqualTo(new DigestText("HM-1 was finished.", Start, Now)));
            Assert.That(digest!.PeriodFrom.Offset, Is.EqualTo(TimeSpan.Zero));
        });
    }

    [Test]
    public void Should_AcceptTheLongestText() =>
        Assert.That(DigestRules.TryRead(new DigestBody(new string('a', 2000), Start, Now), Now, out _, out _), Is.True);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("a\0b")]
    public void Should_RefuseTheBody_When_ItCannotBeStored(string? body)
    {
        DigestRules.TryRead(new DigestBody(body, Start, Now), Now, out _, out var refused);

        Assert.That(refused?.Keys, Is.EqualTo(new[] { "body" }));
    }

    [Test]
    public void Should_RefuseTheBody_When_ItIsOneCharacterTooLong()
    {
        DigestRules.TryRead(new DigestBody(new string('a', 2001), Start, Now), Now, out _, out var refused);

        Assert.That(refused?.Keys, Is.EqualTo(new[] { "body" }));
    }

    [TestCase("2026-12-16T09:00:00Z", "2026-12-16T09:00:00Z", "periodFrom")]
    [TestCase("2026-12-16T09:00:00Z", "2026-12-16T08:00:00Z", "periodFrom")]
    [TestCase("2026-12-16T00:00:00Z", "2026-12-16T09:00:01Z", "periodTo")]
    [TestCase(null, "2026-12-16T09:00:00Z", "periodFrom")]
    [TestCase("2026-12-16T00:00:00Z", null, "periodTo")]
    public void Should_RefuseThePeriodMember_When_ThePeriodIsNotOne(string? from, string? to, string member)
    {
        var sent = new DigestBody("Text.", from is null ? null : Utc(from), to is null ? null : Utc(to));

        DigestRules.TryRead(sent, Now, out _, out var refused);

        Assert.That(refused?.Keys, Is.EqualTo(new[] { member }));
    }

    [Test]
    public void Should_RefuseEveryMember_When_NoBodyIsSent()
    {
        DigestRules.TryRead(null, Now, out _, out var refused);

        Assert.That(refused?.Keys, Is.EquivalentTo(new[] { "body", "periodFrom", "periodTo" }));
    }

    private static DateTimeOffset Utc(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
}
