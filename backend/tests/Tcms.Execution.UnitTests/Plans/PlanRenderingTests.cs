using Tcms.Execution.Persistence;
using Tcms.Execution.Plans;
using Tcms.Execution.Statistics;
using Tcms.Http.Contract;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.UnitTests.Plans;

/// <summary>A plan row as served and as versioned.</summary>
[TestFixture]
public sealed class PlanRenderingTests
{
    private static readonly Guid Id = new("00000000-0000-0000-0000-0000000000a0");
    private static readonly Guid Company = new("00000000-0000-0000-0000-0000000000c0");
    private static readonly Guid Suite = new("00000000-0000-0000-0000-00000000a001");
    private static readonly DateTimeOffset Now = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void Should_BeADraftAtVersion1_When_APlanIsCreated()
    {
        var plan = Row(new DateOnly(2026, 9, 30), """[{"metric":"coverage","op":">=","value":80}]""");

        var view = PlanViews.Render(plan, 3, new Dictionary<string, long> { ["A"] = 2 }, Scope(), [], new PlanMeasures(25d, 50d, 1, 2));

        Assert.Multiple(() =>
        {
            Assert.That(view.Status, Is.EqualTo(TestPlanSummaryStatus.DRAFT));
            Assert.That(view.CurrentVersionNo, Is.EqualTo(1));
            Assert.That(view.LockVersion, Is.Zero);
            Assert.That(view.Key, Is.EqualTo("TP-7"));
            Assert.That(view.KeySeq, Is.EqualTo(7));
            Assert.That(view.CaseCount, Is.EqualTo(3));
            Assert.That(view.Sections.Select(section => (section.Name, section.CaseCount)), Is.EqualTo(new[] { ("A", 2), ("B", 0) }));
            Assert.That(view.SuiteIds, Is.EqualTo(new[] { Suite }));
            Assert.That(view.MilestoneDate, Is.EqualTo(new DateTimeOffset(2026, 9, 30, 0, 0, 0, TimeSpan.Zero)));
            Assert.That(view.ExitCriteria, Has.Count.EqualTo(1));
            Assert.That(view.ExitCriteriaTotal, Is.EqualTo(2));
            Assert.That(view.ExitCriteriaMet, Is.EqualTo(1));
            Assert.That(view.PassRate, Is.EqualTo(25d));
            Assert.That(view.Coverage, Is.EqualTo(50d));
            Assert.That(view.Archived, Is.False);
        });
    }

    [Test]
    public void Should_ServeNoMilestoneDate_When_NoneIsStored()
    {
        var view = PlanViews.Render(
            Row(null, null), 0, new Dictionary<string, long>(), PlanScope.Empty(), [], new PlanMeasures(null, null, 0, 0));

        Assert.That(view.MilestoneDate, Is.Null);
    }

    [Test]
    public void Should_HashTheSameContentAlike_When_RenderedTwice()
    {
        var plan = Row(new DateOnly(2026, 9, 30), null);

        var first = PlanSnapshot.Of(plan, Scope()).Rendered();
        var again = PlanSnapshot.Of(plan, Scope()).Rendered();
        var other = PlanSnapshot.Of(plan, PlanScope.Empty()).Rendered();

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(first));
            Assert.That(first.Hash, Has.Length.EqualTo(64));
            Assert.That(other.Hash, Is.Not.EqualTo(first.Hash));
            Assert.That(first.Text, Does.Contain("\"milestoneDate\":\"2026-09-30\""));
            Assert.That(first.Text, Does.Contain("\"suiteIds\""));
        });
    }

    [Test]
    public void Should_RecordAnUnpinnedVersion_When_APlanIsVersioned()
    {
        var version = TestPlanVersion.Of(Id, Company, Id, 1, "{}", "hash", Company, Now);

        Assert.Multiple(() =>
        {
            Assert.That(version.VersionNo, Is.EqualTo(1));
            Assert.That(version.Pinned, Is.False);
            Assert.That(version.CreatedAt, Is.EqualTo(Now.UtcDateTime));
        });
    }

    private static PlanScope Scope() =>
        new([Suite], [], [], [new PlanScope.Section("A", 0, [], [], []), new PlanScope.Section("B", 1, [], [], [])]);

    private static TestPlanRow Row(DateOnly? milestone, string? exit) =>
        TestPlanRow.Create(
            Id, Company, Company, "TP-7", 7,
            new PlanEdit("Release", null, "GA", milestone, PlanScope.Empty(), null, null, null, null),
            null, exit, Company, null, Now);
}
