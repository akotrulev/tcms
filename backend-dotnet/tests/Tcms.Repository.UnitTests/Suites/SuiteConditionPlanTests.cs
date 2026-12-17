using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>
/// <c>SuiteConditions.reconcile</c>'s algorithm. The invariant that matters: an attachment keeps its id across a reorder
/// (the opt-outs key on it and cascade with it), a retired entry is neither removed nor reused, and the two kinds are independent.
/// </summary>
[TestFixture]
public sealed class SuiteConditionPlanTests
{
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid Suite = Guid.Parse("0193f000-0000-7000-8000-00000000e001");
    private static readonly Guid Login = Guid.Parse("0193f000-0000-7000-8000-00000000d001");
    private static readonly Guid Cleanup = Guid.Parse("0193f000-0000-7000-8000-00000000d002");
    private static readonly Guid Retired = Guid.Parse("0193f000-0000-7000-8000-00000000d003");

    private static SuiteCondition Row(string id, Guid conditionId, string kind, int position) =>
        SuiteCondition.Of(Guid.Parse($"0193f000-0000-7000-8000-0000000{id}"), Company, Suite, conditionId, kind, position);

    private static IReadOnlySet<Guid> Live(params Guid[] ids) => ids.ToHashSet();

    [Test]
    public void Should_AddEveryEntryWithPositionsFromTheArray_When_NothingIsAttached()
    {
        var plan = SuiteConditionPlan.Compute([], Live(Login, Cleanup), [Cleanup, Login], [Login]);

        Assert.That(
            plan.Added,
            Is.EqualTo(new[] { (Cleanup, "PRE", 0), (Login, "PRE", 1), (Login, "POST", 0) }));
    }

    [Test]
    public void Should_KeepTheAttachmentAndMoveItInPlace_When_TheListIsReordered()
    {
        var login = Row("0f001", Login, "PRE", 0);
        var cleanup = Row("0f002", Cleanup, "PRE", 1);

        var plan = SuiteConditionPlan.Compute([login, cleanup], Live(Login, Cleanup), [Cleanup, Login], []);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Moved, Is.EqualTo(new[] { (cleanup, 0), (login, 1) }));
            Assert.That(plan.Added, Is.Empty);
            Assert.That(plan.Stale, Is.Empty);
        });
    }

    [Test]
    public void Should_DropTheAttachment_When_ItIsNotResubmitted()
    {
        var login = Row("0f001", Login, "PRE", 0);

        var plan = SuiteConditionPlan.Compute([login], Live(Login), [], []);

        Assert.That(plan.Stale, Is.EqualTo(new[] { login }));
    }

    [Test]
    public void Should_NeitherDropNorReuseAnAttachmentToARetiredEntry_When_TheSuiteIsSaved()
    {
        var old = Row("0f003", Retired, "PRE", 0);

        var plan = SuiteConditionPlan.Compute([old], Live(Login), [Login], []);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Stale, Is.Empty);
            Assert.That(plan.Moved, Is.Empty);
            Assert.That(plan.Added, Is.EqualTo(new[] { (Login, "PRE", 0) }));
        });
    }

    [Test]
    public void Should_CollapseADuplicateRowFirstWinning_When_TheSameEntryIsAttachedTwice()
    {
        var first = Row("0f001", Login, "PRE", 0);
        var second = Row("0f002", Login, "PRE", 1);

        var plan = SuiteConditionPlan.Compute([first, second], Live(Login), [Login], []);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Stale, Is.EqualTo(new[] { second }));
            Assert.That(plan.Moved, Is.EqualTo(new[] { (first, 0) }));
        });
    }

    [Test]
    public void Should_TreatTheTwoKindsIndependently_When_OneEntryIsSetupAndCleanup()
    {
        var setup = Row("0f001", Login, "PRE", 0);
        var cleanup = Row("0f002", Login, "POST", 0);

        var plan = SuiteConditionPlan.Compute([setup, cleanup], Live(Login), [Login], []);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Stale, Is.EqualTo(new[] { cleanup }));
            Assert.That(plan.Moved, Is.EqualTo(new[] { (setup, 0) }));
        });
    }
}
