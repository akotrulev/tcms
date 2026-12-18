using Tcms.Execution.Plans;

namespace Tcms.Execution.UnitTests.Plans;

/// <summary>What an edit leaves alone and what it clears (<c>PlanEdit.validateUpdate</c>).</summary>
[TestFixture]
public sealed class PlanUpdateRulesTests
{
    private static readonly Guid Suite = new("00000000-0000-0000-0000-00000000a001");
    private static readonly Guid Case = new("00000000-0000-0000-0000-00000000c001");

    private static readonly PlanWriteBody Rename = new("Release 4.4", null, null, null, null, null, null, null, null, null, null, null);

    private static readonly PlanScope Stored =
        new([Suite], [Case], ["smoke"], [new PlanScope.Section("Edit", 0, [], [Case], [])]);

    [Test]
    public void Should_KeepTheStoredScope_When_NoListIsSent()
    {
        var edit = Valid(Rename, Stored);

        Assert.That(edit.Scope, Is.EqualTo(Stored));
    }

    [Test]
    public void Should_ClearTheScope_When_EveryListIsSentEmpty()
    {
        var edit = Valid(Rename with { SuiteIds = [], CaseIds = [], Tags = [], Sections = [] }, Stored);

        Assert.That(edit.Scope, Is.EqualTo(PlanScope.Empty()));
    }

    [Test]
    public void Should_ReplaceOneArmAndKeepTheRest_When_OneListIsSent()
    {
        var edit = Valid(Rename with { SuiteIds = [] }, Stored);

        Assert.That(edit.Scope, Is.EqualTo(Stored with { SuiteIds = [] }));
    }

    [TestCase(false, true, "suiteIds", "One of the selected suites is not in this project any more.")]
    [TestCase(true, false, "caseIds", "One of the selected cases is not in this project any more.")]
    public void Should_SurfaceAStoredId_When_ItHasSinceBeenDeleted(bool suiteLive, bool caseLive, string field, string message)
    {
        var outcome = PlanEdit.ValidateUpdate(
            Rename,
            Stored,
            suiteLive ? new HashSet<Guid> { Suite } : [],
            caseLive ? new HashSet<Guid> { Case } : []);

        Assert.That(((PlanEdit.Outcome.Invalid)outcome).Errors[field], Is.EqualTo(new[] { message }));
    }

    private static PlanEdit Valid(PlanWriteBody request, PlanScope stored) =>
        ((PlanEdit.Outcome.Valid)PlanEdit.ValidateUpdate(request, stored, new HashSet<Guid> { Suite }, new HashSet<Guid> { Case })).Edit;
}
