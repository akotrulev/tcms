using Tcms.Http.Contract;

namespace Tcms.Billing.UnitTests;

/// <summary>Money needs a currency and hours refuse one (019 D-h).</summary>
[TestFixture]
public sealed class BudgetEditTests
{
    private const string MoreThanZero = "A budget has to be more than zero.";

    [Test]
    public void Should_AskForABasis_When_NoneIsSent() =>
        Assert.That(
            BudgetEdit.Validate(new BudgetBody(null, 10, null)).Refusal,
            Is.EqualTo(new Refusal("basis", "A budget needs a basis.")));

    [TestCase(null, MoreThanZero)]
    [TestCase(0.0, MoreThanZero)]
    [TestCase(-5.0, MoreThanZero)]
    [TestCase(0.001, MoreThanZero)]
    [TestCase(1000000000000.0, "A budget is at most 999999999999.99.")]
    public void Should_RefuseTheAmount_When_TheColumnCannotHoldIt(double? amount, string sentence) =>
        Assert.That(
            BudgetEdit.Validate(new BudgetBody("HOURS", amount, null)).Refusal, Is.EqualTo(new Refusal("amount", sentence)));

    [TestCase(null)]
    [TestCase("euro")]
    public void Should_AskForACurrency_When_AMoneyBudgetHasNone(string? currency) =>
        Assert.That(
            BudgetEdit.Validate(new BudgetBody("MONEY", 10, currency)).Refusal,
            Is.EqualTo(new Refusal("currency", "A budget in money needs a three-letter ISO 4217 currency code.")));

    [Test]
    public void Should_RefuseTheCurrency_When_AnHoursBudgetCarriesOne() =>
        Assert.That(
            BudgetEdit.Validate(new BudgetBody("HOURS", 10, "EUR")).Refusal,
            Is.EqualTo(new Refusal("currency", "A budget in hours has no currency.")));

    [TestCase(null)]
    [TestCase("  ")]
    public void Should_StoreNoCurrency_When_AnHoursBudgetSendsABlankOne(string? currency) =>
        Assert.That(
            BudgetEdit.Validate(new BudgetBody("HOURS", 10, currency)).Edit,
            Is.EqualTo(new BudgetEdit(BudgetBasis.HOURS, 10.00m, null)));

    [Test]
    public void Should_KeepTheCurrency_When_TheBudgetIsMoney() =>
        Assert.That(
            BudgetEdit.Validate(new BudgetBody("MONEY", 40000.005, "EUR")).Edit,
            Is.EqualTo(new BudgetEdit(BudgetBasis.MONEY, 40000.01m, "EUR")));

    [TestCase("MONEY", true)]
    [TestCase("money", false)]
    [TestCase(null, true)]
    public void Should_ReadABasis_When_ItIsOneTheContractLists(string? basis, bool readable) =>
        Assert.That(new BudgetBody(basis, 1, null).HasReadableBasis(), Is.EqualTo(readable));
}
