using Tcms.Repository.Persistence;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Persistence;

/// <summary>The three row mutators only a bulk edit calls: each stamps the actor and moves the version, as the Java <c>@Version</c> did on any change.</summary>
[TestFixture]
public sealed class TestCaseBulkBehaviourTests
{
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000d401");
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000d402");
    private static readonly Guid Author = Guid.Parse("0193f000-0000-7000-8000-00000000d403");
    private static readonly Guid Actor = Guid.Parse("0193f000-0000-7000-8000-00000000d404");
    private static readonly Guid Owner = Guid.Parse("0193f000-0000-7000-8000-00000000d405");
    private static readonly Guid Elsewhere = Guid.Parse("0193f000-0000-7000-8000-00000000d406");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static TestCase Created() =>
        TestCase.Create(Guid.Parse("0193f000-0000-7000-8000-00000000d407"), Company, Project, "TC-1", 1, ValidOf(Request()).Edit, Author, null, Now);

    [Test]
    public void Should_StoreTheStatusAndTheReasonTogether_When_TheAutomationStatusChanges()
    {
        var row = Created();

        row.ApplyAutomationStatus("NOT_AUTOMATABLE", "Needs a card terminal", Actor, Now.AddHours(1));

        Assert.Multiple(() =>
        {
            Assert.That((row.AutomationStatus, row.NotAutomatableReason), Is.EqualTo(("NOT_AUTOMATABLE", "Needs a card terminal")));
            Assert.That((row.UpdatedBy, row.UpdatedAt, row.LockVersion), Is.EqualTo((Actor, Now.AddHours(1).UtcDateTime, 1L)));
        });
    }

    [Test]
    public void Should_ClearTheReason_When_ItMovesAwayFromNotAutomatable()
    {
        var row = Created();
        row.ApplyAutomationStatus("NOT_AUTOMATABLE", "why", Actor, Now);

        row.ApplyAutomationStatus("MANUAL", null, Actor, Now);

        Assert.That((row.AutomationStatus, row.NotAutomatableReason, row.LockVersion), Is.EqualTo(("MANUAL", (string?)null, 2L)));
    }

    [Test]
    public void Should_AssignAndThenClearTheOwner()
    {
        var row = Created();

        row.AssignOwner(Owner, Actor, Now);
        var assigned = row.OwnerId;
        row.AssignOwner(null, Actor, Now);

        Assert.Multiple(() =>
        {
            Assert.That(assigned, Is.EqualTo(Owner));
            Assert.That(row.OwnerId, Is.Null, "null is the unassign, not an absent argument");
            Assert.That(row.LockVersion, Is.EqualTo(2));
        });
    }

    [Test]
    public void Should_RelocateTheCase_When_ItMovesToASuite()
    {
        var row = Created();

        row.MoveToSuite(Elsewhere, Actor, Now.AddMinutes(5));

        Assert.That((row.SuiteId, row.UpdatedBy, row.UpdatedAt, row.LockVersion), Is.EqualTo((Elsewhere, Actor, Now.AddMinutes(5).UtcDateTime, 1L)));
    }
}
