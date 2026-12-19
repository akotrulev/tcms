namespace Tcms.Time.UnitTests;

[TestFixture]
public sealed class TimesheetRulesTests
{
    private static readonly Guid Mine = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Other = new("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Second = new("00000000-0000-0000-0000-000000000003");

    private static readonly IReadOnlyDictionary<Guid, string> Approvable =
        new Dictionary<Guid, string> { [Mine] = "Storefront", [Second] = "Loyalty" };

    [Test]
    public void Should_BeApprovable_When_ThePeriodNamesNoProjectAtAll() =>
        Assert.That(TimesheetRules.IsApprovableBy([null, null], Approvable), Is.True);

    [Test]
    public void Should_BeApprovableWhole_When_OneEntryNamesTheApproversProject() =>
        Assert.That(TimesheetRules.IsApprovableBy([Other, null, Mine], Approvable), Is.True);

    [Test]
    public void Should_NotBeApprovable_When_EveryNamedProjectIsSomebodyElses() =>
        Assert.That(TimesheetRules.IsApprovableBy([Other, null], Approvable), Is.False);

    [Test]
    public void Should_TotalTheApproversProjectsAlone_When_APeriodSpansOthers()
    {
        var totals = TimesheetRules.Totals(
            [(Second, 0.10m), (Other, 9m), (Mine, 3m), (null, 4m), (Second, 0.20m)], Approvable);

        Assert.That(
            totals.Select(total => (total.ProjectName, total.Hours)),
            Is.EqualTo(new[] { ("Loyalty", 0.3), ("Storefront", 3.0) }));
    }

    [TestCase(null, 6)]
    [TestCase(-3, 1)]
    [TestCase(0, 1)]
    [TestCase(12, 12)]
    [TestCase(25, 24)]
    public void Should_BoundTheCountOfPeriods_When_ALimitIsAsked(int? limit, int wanted) =>
        Assert.That(TimesheetService.Wanted(limit), Is.EqualTo(wanted));
}
