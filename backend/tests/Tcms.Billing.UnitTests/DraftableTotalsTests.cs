using Tcms.Http.Contract;
using static Tcms.Billing.UnitTests.InvoiceWorld;

namespace Tcms.Billing.UnitTests;

/// <summary>The draftable tile: one figure per currency, rounded once (019 D-l, plan 032 D3).</summary>
[TestFixture]
public sealed class DraftableTotalsTests
{
    [Test]
    public void Should_SumPerCurrencyInCodeOrder_When_TwoCardsDiffer()
    {
        var totals = DraftableTotals.Of(
            [Hour(1, Mira, Storefront, 10.00m), Hour(2, Tomas, Portal, 4.00m)],
            new Dictionary<Guid, PricedCard>
            {
                [Storefront] = Card("EUR", Rung(1, RateCardScope.ALL_ROLES, 78.00m)),
                [Portal] = Card("CHF", Rung(2, RateCardScope.ALL_ROLES, 120.00m)),
            },
            NoRoles);

        Assert.That(totals, Is.EqualTo(new[] { new Money(480.00m, "CHF"), new Money(780.00m, "EUR") }));
    }

    /// <summary>Two quarter hours at 10.01 are 5.005: rounded once it is 5.01, rounded per hour 5.00.</summary>
    [Test]
    public void Should_RoundOnceAtTheEnd_When_EachHourHasFourPlaces()
    {
        var totals = DraftableTotals.Of(
            [Hour(1, Mira, Storefront, 0.25m), Hour(2, Tomas, Storefront, 0.25m)],
            new Dictionary<Guid, PricedCard> { [Storefront] = Card("EUR", Rung(1, RateCardScope.ALL_ROLES, 10.01m)) },
            NoRoles);

        Assert.That(totals, Is.EqualTo(new[] { new Money(5.01m, "EUR") }));
    }

    [Test]
    public void Should_CountNothing_When_TheProjectHasNoCardOrTheHourNoRate()
    {
        var totals = DraftableTotals.Of(
            [Hour(1, Mira, Portal, 1.00m), Hour(2, Mira, Storefront, 1.00m, new DateOnly(2025, 1, 1))],
            new Dictionary<Guid, PricedCard> { [Storefront] = Card("EUR", Rung(1, RateCardScope.ALL_ROLES, 78.00m)) },
            NoRoles);

        Assert.That(totals, Is.Empty);
    }
}
