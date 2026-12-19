using Tcms.Execution.Persistence;
using Tcms.Execution.Plans;

namespace Tcms.Execution.UnitTests.Plans;

/// <summary>
/// Plan scope normalization, pure. Ported from <c>backend/src/test/java/com/tcms/execution/PlanScopeTest.java</c>: the response,
/// the version hash and the written rows must agree on one value for one membership.
/// </summary>
[TestFixture]
public sealed class PlanScopeTests
{
    private static readonly Guid Company = new("00000000-0000-0000-0000-0000000000c0");
    private static readonly Guid Plan = new("00000000-0000-0000-0000-0000000000a0");
    private static readonly Guid SuiteA = new("00000000-0000-0000-0000-00000000a001");
    private static readonly Guid SuiteB = new("00000000-0000-0000-0000-00000000a002");
    private static readonly Guid CaseA = new("00000000-0000-0000-0000-00000000c001");
    private static readonly Guid CaseB = new("00000000-0000-0000-0000-00000000c002");

    [Test]
    public void Should_WriteNoLine_When_TheScopeIsEmpty()
    {
        var empty = PlanScope.Empty();

        Assert.Multiple(() =>
        {
            Assert.That(empty.ItemCount(), Is.Zero);
            Assert.That(PlanScopeItem.RowsOf(Company, Plan, empty, NewId), Is.Empty);
        });
    }

    [Test]
    public void Should_SortAndDedupeTheArms_When_TheyRepeat()
    {
        var scope = PlanScope.Of([SuiteB, SuiteA, SuiteB], [CaseB, CaseA], ["smoke", "api", "smoke"], []);

        Assert.Multiple(() =>
        {
            Assert.That(scope.SuiteIds, Is.EqualTo(new[] { SuiteA, SuiteB }));
            Assert.That(scope.CaseIds, Is.EqualTo(new[] { CaseA, CaseB }));
            Assert.That(scope.Tags, Is.EqualTo(new[] { "api", "smoke" }));
        });
    }

    [Test]
    public void Should_DropNulls_When_AnArmCarriesThem()
    {
        var scope = PlanScope.Of([SuiteA, null], [null], ["api", null], null);

        Assert.Multiple(() =>
        {
            Assert.That(scope.SuiteIds, Is.EqualTo(new[] { SuiteA }));
            Assert.That(scope.CaseIds, Is.Empty);
            Assert.That(scope.Tags, Is.EqualTo(new[] { "api" }));
            Assert.That(scope.Sections, Is.Empty);
        });
    }

    [Test]
    public void Should_SplitTheArmsAndRenumberTheSections_When_RowsAreReadBack()
    {
        var scope = PlanScope.OfItems(
        [
            Suite(SuiteA, null, 0),
            Case(CaseA, "Edit", 4),
            Tag("smoke", "Create", 2),
            Suite(SuiteB, "Create", 2),
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(scope.SuiteIds, Is.EqualTo(new[] { SuiteA }));
            Assert.That(scope.CaseIds, Is.Empty);
            Assert.That(scope.Sections.Select(section => (section.Name, section.Position)), Is.EqualTo(new[] { ("Create", 0), ("Edit", 1) }));
            Assert.That(scope.Sections[0].SuiteIds, Is.EqualTo(new[] { SuiteB }));
            Assert.That(scope.Sections[0].Tags, Is.EqualTo(new[] { "smoke" }));
            Assert.That(scope.Sections[1].CaseIds, Is.EqualTo(new[] { CaseA }));
        });
    }

    [Test]
    public void Should_KeepAnEmptySection_When_ARowHasNoTarget()
    {
        var scope = PlanScope.OfItems([Section("Navigation", 0)]);

        Assert.That(scope.Sections, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(scope.Sections[0].Name, Is.EqualTo("Navigation"));
            Assert.That(scope.Sections[0].IsEmpty(), Is.True);
        });
    }

    [Test]
    public void Should_CountRowsRatherThanTargets_When_ASectionIsEmpty()
    {
        var scope = PlanScope.OfItems([Suite(SuiteA, null, 0), Tag("smoke", null, 0), Section("Navigation", 1), Case(CaseA, "Edit", 2)]);

        Assert.That(scope.ItemCount(), Is.EqualTo(4));
    }

    [Test]
    public void Should_SpanBothLevels_When_EveryIdIsAsked()
    {
        var scope = PlanScope.OfItems([Suite(SuiteA, null, 0), Suite(SuiteB, "Create", 1), Case(CaseA, null, 0), Case(CaseB, "Create", 1)]);

        Assert.Multiple(() =>
        {
            Assert.That(scope.AllSuiteIds(), Is.EquivalentTo(new[] { SuiteA, SuiteB }));
            Assert.That(scope.AllCaseIds(), Is.EquivalentTo(new[] { CaseA, CaseB }));
        });
    }

    [Test]
    public void Should_ReadBackTheSameScope_When_ItIsWrittenToRows()
    {
        var scope = PlanScope.OfItems(
        [
            Suite(SuiteB, null, 0), Suite(SuiteA, null, 0), Tag("smoke", null, 0), Section("Navigation", 3),
            Case(CaseA, "Edit", 1), Tag("api", "Edit", 1),
        ]);

        var roundTripped = PlanScope.OfItems(PlanScopeItem.RowsOf(Company, Plan, scope, NewId));

        Assert.Multiple(() =>
        {
            Assert.That(roundTripped.Equals(scope), Is.True);
            Assert.That(roundTripped.GetHashCode(), Is.EqualTo(scope.GetHashCode()));
        });
    }

    [Test]
    public void Should_Differ_When_ASectionOrAnArmChanges()
    {
        var scope = PlanScope.OfItems([Suite(SuiteA, null, 0), Case(CaseA, "Edit", 1)]);

        Assert.Multiple(() =>
        {
            Assert.That(scope.Equals(PlanScope.OfItems([Suite(SuiteA, null, 0), Case(CaseB, "Edit", 1)])), Is.False);
            Assert.That(scope.Equals(PlanScope.OfItems([Suite(SuiteB, null, 0), Case(CaseA, "Edit", 1)])), Is.False);
            Assert.That(scope.Equals(PlanScope.OfItems([Suite(SuiteA, null, 0), Case(CaseA, "Create", 1)])), Is.False);
            Assert.That(scope.Equals((PlanScope?)null), Is.False);
            Assert.That(scope!.Sections[0].Equals((PlanScope.Section?)null), Is.False);
        });
    }

    [Test]
    public void Should_Refuse_When_ARowNamesTwoTargetsOrNothingAtAll()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => PlanScopeItem.Of(NewId(), Company, Plan, SuiteA, CaseA, null, null, 0), Throws.ArgumentException);
            Assert.That(() => PlanScopeItem.Of(NewId(), Company, Plan, null, null, null, null, 0), Throws.ArgumentException);
        });
    }

    private static Guid NewId() => Plan;

    private static PlanScopeItem Suite(Guid id, string? section, int ordinal) =>
        PlanScopeItem.Of(NewId(), Company, Plan, id, null, null, section, ordinal);

    private static PlanScopeItem Case(Guid id, string? section, int ordinal) =>
        PlanScopeItem.Of(NewId(), Company, Plan, null, id, null, section, ordinal);

    private static PlanScopeItem Tag(string tag, string? section, int ordinal) =>
        PlanScopeItem.Of(NewId(), Company, Plan, null, null, tag, section, ordinal);

    private static PlanScopeItem Section(string name, int ordinal) =>
        PlanScopeItem.Of(NewId(), Company, Plan, null, null, null, name, ordinal);
}
