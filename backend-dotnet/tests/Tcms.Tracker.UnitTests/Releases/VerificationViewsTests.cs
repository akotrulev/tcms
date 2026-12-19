using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using LastResultRow = Tcms.Tracker.Releases.LastResult;

namespace Tcms.Tracker.UnitTests.Releases;

[TestFixture]
public sealed class VerificationViewsTests
{
    [Test]
    public void Should_ListCasesByKeyWithWhatTheyLastDid_When_SomeNeverRan()
    {
        var cases = new[] { new CaseRef(First, "TC-2", "second"), new CaseRef(Second, "TC-1", "first") };
        var executed = new DateTime(2026, 7, 1, 9, 0, 0, DateTimeKind.Utc);
        var results = new Dictionary<Guid, LastResultRow> { [First] = new(First, "FAILED", executed, "2.4") };

        var views = VerificationViews.LinkedCases(cases, results);

        Assert.Multiple(() =>
        {
            Assert.That(views.Select(view => view.CaseKey), Is.EqualTo(new[] { "TC-1", "TC-2" }));
            Assert.That(views[0].LastResultKind, Is.Null);
            Assert.That(views[1].LastResultKind, Is.EqualTo(StatusKind.FAILED));
            Assert.That(views[1].LastReleaseVersion, Is.EqualTo("2.4"));
        });
    }

    [Test]
    public void Should_HaveNoResultKind_When_TheHealthRowHoldsNoResult()
    {
        var results = new Dictionary<Guid, LastResultRow> { [First] = new(First, null, null, null) };

        var views = VerificationViews.LinkedCases([new CaseRef(First, "TC-1", "case")], results);

        Assert.That(views.Single().LastResultKind, Is.Null);
    }

    [Test]
    public void Should_GroupTheIssuesByCaseAndDropAnUnknownOne_When_ReadFromTheCasesEnd()
    {
        var issues = new Dictionary<Guid, IssueRef> { [Second] = new("ACME-1", "story", IssueLevel.STORY) };

        var byCase = VerificationViews.ByCase([(First, Second), (First, Third), (Third, Third)], issues);

        Assert.Multiple(() =>
        {
            Assert.That(byCase.Select(entry => entry.CaseId), Is.EqualTo(new[] { First }));
            Assert.That(byCase.SelectMany(entry => entry.Issues).Select(issue => issue.Key), Is.EqualTo(new[] { "ACME-1" }));
        });
    }
}
