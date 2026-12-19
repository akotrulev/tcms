namespace Tcms.Staffing.UnitTests;

[TestFixture]
public sealed class StaffingViewsTests
{
    [TestCase("2020-09-17", "2026-09-17", 6)]
    [TestCase("2020-09-18", "2026-09-17", 5)]
    [TestCase("2020-10-01", "2026-09-17", 5)]
    [TestCase("2026-09-17", "2026-09-17", 0)]
    [TestCase("2027-09-17", "2026-09-17", -1)]
    [TestCase("2027-09-16", "2026-09-17", 0)]
    public void Should_CountWholeYears_When_ADateIsGiven(string since, string today, int years) =>
        Assert.That(
            StaffingViews.WholeYears(
                DateOnly.ParseExact(since, "yyyy-MM-dd", null), DateOnly.ParseExact(today, "yyyy-MM-dd", null)),
            Is.EqualTo(years));

    [TestCase("8", "16", 50)]
    [TestCase("1", "8", 13)]
    [TestCase("24", "16", 150)]
    public void Should_RoundHalfUp_When_ApprovedHoursAreSetAgainstAllocatedCapacity(string approved, string allocated, int percent) =>
        Assert.That(StaffingViews.Utilisation(Hours(approved), Hours(allocated)), Is.EqualTo(percent));

    [Test]
    public void Should_BeZero_When_AnAllocatedPersonHasNoApprovedHour() =>
        Assert.That(StaffingViews.Utilisation(null, 16m), Is.Zero);

    [Test]
    public void Should_BeNullAndNotZero_When_NobodyAllocatedThePerson() =>
        Assert.That(StaffingViews.Utilisation(8m, 0.00m), Is.Null);

    private static decimal Hours(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
