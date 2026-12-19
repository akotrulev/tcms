using Tcms.Http.Contract;
using static Tcms.Billing.UnitTests.InvoiceWorld;

namespace Tcms.Billing.UnitTests;

/// <summary>The note that counts the hours left off an invoice (019 D-g).</summary>
[TestFixture]
public sealed class ExclusionBucketsTests
{
    private static readonly IReadOnlyDictionary<Guid, string> People = new Dictionary<Guid, string>
    {
        [Mira] = "Mira Sund",
        [Tomas] = "Tomas Ek",
    };

    [Test]
    public void Should_NameTheMostHoursFirstWithoutTrailingZeros_When_TwoPeopleHaveSome()
    {
        var bucket = ExclusionBuckets.Of(
            ExcludedHoursReason.NOT_APPROVED,
            [new PersonHours(Mira, 6.00m), new PersonHours(Tomas, 7.25m), new PersonHours(Mira, 0.50m)],
            People);

        Assert.That(
            bucket,
            Is.EqualTo(new ExcludedHours("Tomas Ek 7.25h · Mira Sund 6.5h", 13.75, ExcludedHoursReason.NOT_APPROVED)));
    }

    [Test]
    public void Should_OrderByName_When_TwoPeopleHaveTheSameHours()
    {
        var bucket = ExclusionBuckets.Of(
            ExcludedHoursReason.NO_RATE,
            [new PersonHours(Tomas, 10.00m), new PersonHours(Mira, 10.00m), new PersonHours(Id(0x22), 1.00m)],
            People);

        Assert.That(bucket?.Detail, Is.EqualTo("Mira Sund 10h · Tomas Ek 10h · Unknown 1h"));
    }

    [Test]
    public void Should_BeAbsent_When_ThereAreNoHours() =>
        Assert.That(ExclusionBuckets.Of(ExcludedHoursReason.NO_RATE, [], People), Is.Null);
}
