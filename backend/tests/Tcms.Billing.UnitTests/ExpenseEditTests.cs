namespace Tcms.Billing.UnitTests;

/// <summary>An expense's field errors, in the Java's words.</summary>
[TestFixture]
public sealed class ExpenseEditTests
{
    private static readonly ExpenseBody Good = new(
        new Guid("50007000-0000-4000-8000-000000000001"), new DateOnly(2026, 1, 1), "  A laptop ", 900, "EUR");

    [Test]
    public void Should_StripTheDescription_When_TheCostIsRecordable() =>
        Assert.That(ExpenseEdit.Validate(Good).Edit!.Description, Is.EqualTo("A laptop"));

    [Test]
    public void Should_AcceptACreditNote_When_TheAmountIsNegative() =>
        Assert.That(ExpenseEdit.Validate(Good with { Amount = -12.5 }).Edit!.Amount, Is.EqualTo(-12.50m));

    [Test]
    public void Should_AskForAProject_When_NoneIsSent() =>
        Assert.That(
            ExpenseEdit.Validate(Good with { ProjectId = null }).Refusal,
            Is.EqualTo(new Refusal("projectId", "An expense belongs to a project.")));

    [Test]
    public void Should_AskForADate_When_NoneIsSent() =>
        Assert.That(
            ExpenseEdit.Validate(Good with { IncurredOn = null }).Refusal,
            Is.EqualTo(new Refusal("incurredOn", "An expense needs a date.")));

    [TestCase(null)]
    [TestCase("   ")]
    public void Should_AskForADescription_When_ItIsBlank(string? description) =>
        Assert.That(
            ExpenseEdit.Validate(Good with { Description = description }).Refusal,
            Is.EqualTo(new Refusal("description", "An expense needs a description.")));

    [TestCase(500, null)]
    [TestCase(501, "A description is at most 500 characters.")]
    public void Should_HoldTheDescriptionToItsLength_When_ItIsLong(int length, string? sentence) =>
        Assert.That(ExpenseEdit.Validate(Good with { Description = new string('a', length) }).Refusal?.Message, Is.EqualTo(sentence));

    [TestCase(null, "An expense of zero is not a cost.")]
    [TestCase(0.0, "An expense of zero is not a cost.")]
    [TestCase(0.004, "An expense of zero is not a cost.")]
    [TestCase(-1000000000000.0, "An expense is at most 999999999999.99.")]
    public void Should_RefuseTheAmount_When_TheColumnCannotHoldIt(double? amount, string sentence) =>
        Assert.That(ExpenseEdit.Validate(Good with { Amount = amount }).Refusal, Is.EqualTo(new Refusal("amount", sentence)));

    [TestCase(null)]
    [TestCase("eur")]
    public void Should_RefuseTheCurrency_When_ItIsNotThreeUpperCaseLetters(string? currency) =>
        Assert.That(ExpenseEdit.Validate(Good with { Currency = currency }).Refusal?.Field, Is.EqualTo("currency"));
}
