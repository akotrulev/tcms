using Tcms.Http.Contract;
using static Tcms.Billing.UnitTests.InvoiceWorld;

namespace Tcms.Billing.UnitTests;

/// <summary>How a draft's hours become lines (plan 032 D5).</summary>
[TestFixture]
public sealed class InvoiceLinesTests
{
    [Test]
    public void Should_GroupByProjectRungAndRate_When_SeveralHoursShareThem()
    {
        var card = Card("EUR", Rung(1, RateCardScope.ALL_ROLES, 80.00m), Rung(2, RateCardScope.PERSON, 100.00m, person: Mira));

        var pricing = InvoiceLines.Price(
            [
                Hour(1, Tomas, Storefront, 2.00m),
                Hour(2, Mira, Storefront, 1.50m),
                Hour(3, Tomas, Storefront, 3.00m),
                Hour(4, Tomas, Portal, 1.00m),
            ],
            card,
            NoRoles,
            Names);

        Assert.Multiple(() =>
        {
            Assert.That(
                pricing.Lines.Select(line => (line.Key.ProjectId, line.Key.Rate, line.Hours, line.Amount)),
                Is.EqualTo(new[]
                {
                    (Storefront, 100.00m, 1.50m, 150.00m),
                    (Storefront, 80.00m, 5.00m, 400.00m),
                    (Portal, 80.00m, 1.00m, 80.00m),
                }));
            Assert.That(pricing.Total, Is.EqualTo(630.00m));
            Assert.That(pricing.Hours, Is.EqualTo(7.50m));
            Assert.That(pricing.Unpriced, Is.Empty);
        });
    }

    [Test]
    public void Should_OrderByScopeName_When_TwoRungsOfAProjectCostTheSame()
    {
        var held = new HeldRoles(
            new Dictionary<(Guid, Guid), IReadOnlySet<Guid>> { [(Tomas, Storefront)] = new HashSet<Guid> { TestLead } },
            new Dictionary<Guid, IReadOnlySet<Guid>>());
        var card = Card(
            "EUR",
            Rung(1, RateCardScope.ROLE, 90.00m, role: TestLead),
            Rung(2, RateCardScope.PERSON, 90.00m, person: Mira),
            Rung(3, RateCardScope.ALL_ROLES, 90.00m));

        var pricing = InvoiceLines.Price(
            [
                Hour(1, Tomas, Storefront, 1.00m),
                Hour(2, Mira, Storefront, 1.00m),
                Hour(3, Id(0x22), Storefront, 1.00m),
            ],
            card,
            held,
            Names);

        Assert.That(
            pricing.Lines.Select(line => line.Key.Scope),
            Is.EqualTo(new[] { RateCardScope.ALL_ROLES, RateCardScope.PERSON, RateCardScope.ROLE }));
    }

    /// <summary>0.25 h at 10.02 is 2.505: HALF_UP says 2.51, a banker's rounding would say 2.50.</summary>
    [Test]
    public void Should_RoundTheLineHalfUp_When_TheProductHasThreePlaces()
    {
        var pricing = InvoiceLines.Price(
            [Hour(1, Mira, Storefront, 0.25m)], Card("EUR", Rung(1, RateCardScope.ALL_ROLES, 10.02m)), NoRoles, Names);

        Assert.That(pricing.Lines.Select(line => line.Amount), Is.EqualTo(new[] { 2.51m }));
    }

    [Test]
    public void Should_LeaveTheHourUnpriced_When_NoRungIsEffectiveThatDay()
    {
        var early = Hour(1, Mira, Storefront, 4.00m, new DateOnly(2025, 12, 31));

        var pricing = InvoiceLines.Price([early], Card("EUR", Rung(1, RateCardScope.ALL_ROLES, 80.00m)), NoRoles, Names);

        Assert.Multiple(() =>
        {
            Assert.That(pricing.Lines, Is.Empty);
            Assert.That(pricing.Unpriced, Is.EqualTo(new[] { early }));
            Assert.That(pricing.Total, Is.EqualTo(0.00m));
        });
    }

    [Test]
    public void Should_LeaveEveryHourUnpriced_When_TheCardWasDeleted()
    {
        var hour = Hour(1, Mira, Storefront, 4.00m);

        var pricing = InvoiceLines.Price([hour], null, NoRoles, Names);

        Assert.That(pricing.Unpriced, Is.EqualTo(new[] { hour }));
    }
}
