using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>Who may not close an issue when a project asks for a second person (D33).</summary>
[TestFixture]
public sealed class CloseGuardTests
{
    private static readonly Guid Assignee = new("2f000000-0000-4000-8000-00000000000a");
    private static readonly Guid Other = new("2f000000-0000-4000-8000-00000000000b");

    private static ReviewSettings Policy(bool reviewed, bool authorMayApprove) =>
        new(false, false, false, false, 1, authorMayApprove, "KEEP", false, reviewed);

    private static IssueRow Assigned(Guid? assignee) =>
        IssueRows.Of(new IssueEdit("t", null, [], Priority.MEDIUM, null, null, null, null, assignee, null));

    [Test]
    public void Should_Bind_When_TheCallerIsTheAssigneeOfAReviewedProject() =>
        Assert.That(CloseGuard.Binds(Policy(true, false), Assigned(Assignee), Assignee), Is.True);

    [TestCase(false, false)]
    [TestCase(true, true)]
    public void Should_NotBind_When_TheProjectAsksForNoSecondPerson(bool reviewed, bool authorMayApprove) =>
        Assert.That(CloseGuard.Binds(Policy(reviewed, authorMayApprove), Assigned(Assignee), Assignee), Is.False);

    [Test]
    public void Should_NotBind_When_TheCallerIsSomebodyElse() =>
        Assert.That(CloseGuard.Binds(Policy(true, false), Assigned(Assignee), Other), Is.False);

    [Test]
    public void Should_NotBind_When_TheIssueIsUnassigned() =>
        Assert.That(CloseGuard.Binds(Policy(true, false), Assigned(null), Assignee), Is.False);
}
