using Tcms.Execution.Plans;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.UnitTests.Plans;

/// <summary>What each write does to the plan row, and that each is one <c>lockVersion</c>.</summary>
[TestFixture]
public sealed class PlanRowChangesTests
{
    private static readonly Guid Id = new("00000000-0000-0000-0000-0000000000a0");
    private static readonly Guid Company = new("00000000-0000-0000-0000-0000000000c0");
    private static readonly Guid Author = new("00000000-0000-0000-0000-0000000000d0");
    private static readonly Guid Editor = new("00000000-0000-0000-0000-0000000000e0");
    private static readonly DateTimeOffset Created = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 9, 2, 12, 0, 0, TimeSpan.Zero);
    private const string Criteria = """[{"metric":"coverage","op":">=","value":80}]""";

    private static readonly PlanEdit Cleared = new("Release 4.4", null, null, null, PlanScope.Empty(), null, null, null, null);

    [Test]
    public void Should_TakeScalarsAndKeepCriteria_When_TheEditSendsNoList()
    {
        var plan = Row();

        plan.ApplyEdit(Cleared, Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Name, Is.EqualTo("Release 4.4"));
            Assert.That(plan.Description, Is.Null);
            Assert.That(plan.MilestoneName, Is.Null);
            Assert.That(plan.ScopeText, Is.Null);
            Assert.That(plan.EntryCriteria, Is.EqualTo(Criteria));
            Assert.That(plan.ExitCriteria, Is.EqualTo(Criteria));
            Assert.That(plan.UpdatedBy, Is.EqualTo(Editor));
            Assert.That(plan.UpdatedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(plan.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_StoreAnEmptyArray_When_TheEditSendsAnEmptyList()
    {
        var plan = Row();

        plan.ApplyEdit(Cleared with { EntryCriteria = [], ExitCriteria = [] }, Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(plan.EntryCriteria, Is.EqualTo("[]"));
            Assert.That(plan.ExitCriteria, Is.EqualTo("[]"));
        });
    }

    [Test]
    public void Should_BumpOnce_When_AnEditAlsoDemotesAndStampsAVersion()
    {
        var plan = Row();

        plan.ApplyEdit(Cleared, Editor, Later);
        plan.StampVersion(2);
        plan.ReturnToDraftWithEdit();

        Assert.Multiple(() =>
        {
            Assert.That(plan.Status, Is.EqualTo("DRAFT"));
            Assert.That(plan.CurrentVersionNo, Is.EqualTo(2));
            Assert.That(plan.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_MoveAndBump_When_AStatusIsApplied()
    {
        var plan = Row();

        plan.ApplyStatus("IN_REVIEW", Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Status, Is.EqualTo("IN_REVIEW"));
            Assert.That(plan.UpdatedBy, Is.EqualTo(Editor));
            Assert.That(plan.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_StampAndClearTheArchiveMark_When_ArchivedAndBroughtBack()
    {
        var plan = Row();

        plan.ApplyArchived(true, Editor, Later);
        var archivedAt = plan.ArchivedAt;
        plan.ApplyArchived(false, Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(archivedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(plan.ArchivedAt, Is.Null);
            Assert.That(plan.LockVersion, Is.EqualTo(2));
        });
    }

    [Test]
    public void Should_StampTheDeletionAndKeepTheStatus_When_SoftDeleted()
    {
        var plan = Row();

        plan.SoftDelete(Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(plan.DeletedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(plan.Status, Is.EqualTo("DRAFT"));
            Assert.That(plan.LockVersion, Is.EqualTo(1));
        });
    }

    private static TestPlanRow Row() =>
        TestPlanRow.Create(
            Id, Company, Company, "TP-7", 7,
            new PlanEdit("Release", "All of it", "GA", null, PlanScope.Empty(), "In", null, null, null),
            Criteria, Criteria, Author, null, Created);
}
