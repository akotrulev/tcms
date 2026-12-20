using Tcms.Http.Contract;

namespace Tcms.Billing.UnitTests;

/// <summary>A card body's field errors, in the Java's words.</summary>
[TestFixture]
public sealed class RateCardEditTests
{
    private static readonly Guid Id = new("50006000-0000-4000-8000-000000000001");
    private static readonly DateOnly January = new(2026, 1, 1);

    [TestCase(null)]
    [TestCase("eur")]
    [TestCase("EURO")]
    [TestCase("EU")]
    [TestCase("EUR\n")]
    public void Should_RefuseTheCurrency_When_ItIsNotThreeUpperCaseLetters(string? currency) =>
        Assert.That(
            RateCardEdit.Validate(new RateCardBody(Id, currency, [])).Refusal,
            Is.EqualTo(new Refusal("currency", "A currency is a three-letter ISO 4217 code, upper case.")));

    [Test]
    public void Should_HoldNoEntries_When_NoneAreSent() =>
        Assert.That(RateCardEdit.Validate(new RateCardBody(Id, "EUR", null)).Edit!.Entries, Is.Empty);

    [TestCase(null, 1, 95.0, "an entry needs a scope.")]
    [TestCase("ALL_ROLES", 0, 95.0, "an entry needs an effective date.")]
    [TestCase("ALL_ROLES", 1, null, "an hourly rate cannot be negative.")]
    [TestCase("ALL_ROLES", 1, -0.001, "an hourly rate cannot be negative.")]
    [TestCase("ALL_ROLES", 1, 10000000000.0, "an hourly rate is at most 9999999999.99.")]
    [TestCase("ALL_ROLES", 1, 9999999999.995, "an hourly rate is at most 9999999999.99.")]
    [TestCase("ALL_ROLES", 1, 1e300, "an hourly rate is at most 9999999999.99.")]
    [TestCase("PERSON", 1, 95.0, "a PERSON entry has to name a person.")]
    [TestCase("ROLE", 1, 95.0, "a ROLE entry has to name a role.")]
    public void Should_NameTheEntry_When_ItCannotBeWritten(string? scope, int day, double? rate, string sentence)
    {
        DateOnly? from = day == 0 ? null : January;
        var good = new RateCardEntryBody("ALL_ROLES", null, null, 95.0, January);

        var refusal = RateCardEdit.Validate(
            new RateCardBody(Id, "EUR", [good, new RateCardEntryBody(scope, null, null, rate, from)])).Refusal;

        Assert.That(refusal, Is.EqualTo(new Refusal("entries", $"Entry 2: {sentence}")));
    }

    [Test]
    public void Should_NameTheFirstEntry_When_ItIsNull() =>
        Assert.That(
            RateCardEdit.Validate(new RateCardBody(Id, "EUR", [null])).Refusal,
            Is.EqualTo(new Refusal("entries", "Entry 1: an entry needs a scope.")));

    [TestCase("PERSON", true, false)]
    [TestCase("ROLE", false, true)]
    [TestCase("ALL_ROLES", false, false)]
    public void Should_KeepOnlyTheIdItsScopeNeeds_When_BothAreSent(string scope, bool person, bool role)
    {
        var rung = RateCardEdit.Validate(new RateCardBody(Id, "EUR", [new(scope, Id, Id, 95.0, January)])).Edit!.Entries[0];

        Assert.Multiple(() =>
        {
            Assert.That(rung.PersonId.HasValue, Is.EqualTo(person));
            Assert.That(rung.RoleId.HasValue, Is.EqualTo(role));
        });
    }

    [Test]
    public void Should_HoldTheRateAtTwoPlaces_When_ItHasMore() =>
        Assert.That(
            RateCardEdit.Validate(new RateCardBody(Id, "EUR", [new("ALL_ROLES", null, null, 95.005, January)])).Edit!.Entries[0],
            Is.EqualTo(new Rung(RateCardScope.ALL_ROLES, null, null, 95.01m, January)));

    [TestCase("PERSON", true)]
    [TestCase("person", false)]
    [TestCase("TEAM", false)]
    [TestCase(null, true)]
    public void Should_ReadAScope_When_ItIsOneTheContractLists(string? scope, bool readable) =>
        Assert.That(
            new RateCardBody(Id, "EUR", [new(scope, null, null, 1.0, January)]).HasReadableScopes(), Is.EqualTo(readable));
}
