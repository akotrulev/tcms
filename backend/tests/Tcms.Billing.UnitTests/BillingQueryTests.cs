namespace Tcms.Billing.UnitTests;

/// <summary>An empty query parameter is absent; a malformed one is refused.</summary>
[TestFixture]
public sealed class BillingQueryTests
{
    [TestCase(null, true)]
    [TestCase("", true)]
    [TestCase("2026-06-15", true)]
    [TestCase("15.06.2026", false)]
    public void Should_ReadADate_When_ItIsAbsentOrIso(string? value, bool readable) =>
        Assert.That(BillingQuery.TryDate(value, out _), Is.EqualTo(readable));

    [TestCase(null, true)]
    [TestCase("", true)]
    [TestCase("50009000-0000-4000-8000-000000000001", true)]
    [TestCase("acme", false)]
    public void Should_ReadAnId_When_ItIsAbsentOrAUuid(string? value, bool readable) =>
        Assert.That(BillingQuery.TryId(value, out _), Is.EqualTo(readable));
}
