using Tcms.Http.Contract;

namespace Tcms.Billing.UnitTests;

/// <summary>Spent over ceiling at one place, never capped, and unknown where the money cannot be compared.</summary>
[TestFixture]
public sealed class BurnTests
{
    [Test]
    public void Should_DivideTheApprovedHours_When_TheCeilingIsInHours() =>
        Assert.That(Burn.Percent(BudgetBasis.HOURS, 8m, null, 10m, null), Is.EqualTo(125.0m));

    [Test]
    public void Should_RoundAMidpointUp_When_ThePercentageHasAHalf() =>
        Assert.That(Burn.Percent(BudgetBasis.HOURS, 80m, null, 0.1m, null), Is.EqualTo(0.1m));

    [Test]
    public void Should_DivideThePrice_When_TheCeilingIsMoneyInTheSameCurrency() =>
        Assert.That(Burn.Percent(BudgetBasis.MONEY, 4000m, "EUR", 10m, new Money(1000m, "EUR")), Is.EqualTo(25.0m));

    [Test]
    public void Should_BeUnknown_When_AMoneyBudgetCannotBePriced() =>
        Assert.That(Burn.Percent(BudgetBasis.MONEY, 4000m, "EUR", 10m, null), Is.Null);

    [Test]
    public void Should_BeUnknown_When_ThePriceIsInAnotherCurrency() =>
        Assert.That(Burn.Percent(BudgetBasis.MONEY, 4000m, "EUR", 10m, new Money(1000m, "CHF")), Is.Null);

    [Test]
    public void Should_BeUnknown_When_TheCeilingIsZero() =>
        Assert.That(Burn.Percent(BudgetBasis.HOURS, 0m, null, 10m, null), Is.Null);
}
