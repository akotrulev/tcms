using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>The query string of the board and the backlog.</summary>
[TestFixture]
public sealed class BoardFiltersTests
{
    private static readonly BacklogParameters Nothing = new(null, null, null, null, null, null, null, null);

    [Test]
    public void Should_FilterNothing_When_NothingIsSent()
    {
        var (filter, errors) = BoardFilters.Parse(Nothing);

        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Null);
            Assert.That(filter.LabelIds, Is.Empty);
            Assert.That(filter.AssigneeIds, Is.Empty);
            Assert.That(filter.Priorities, Is.Empty);
            Assert.That(filter.Level, Is.Null);
            Assert.That((filter.Unparented, filter.Unscheduled), Is.EqualTo((false, false)));
        });
    }

    [Test]
    public void Should_ReadEveryMember_When_AllAreSent()
    {
        var id = CardWorld.Id(1);

        var (filter, errors) = BoardFilters.Parse(new([id], [id], "ACME-1", " story ", ["high", "LOW"], true, id, false));

        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Null);
            Assert.That(filter.LabelIds, Is.EqualTo(new[] { id }));
            Assert.That(filter.AssigneeIds, Is.EqualTo(new[] { id }));
            Assert.That(filter.EpicKey, Is.EqualTo("ACME-1"));
            Assert.That(filter.Level, Is.EqualTo(IssueLevel.STORY));
            Assert.That(filter.Priorities, Is.EqualTo(new[] { Priority.HIGH, Priority.LOW }));
            Assert.That(filter.Unparented, Is.True);
            Assert.That(filter.ReleaseId, Is.EqualTo(id));
        });
    }

    private static IEnumerable<TestCaseData> Refused()
    {
        yield return new TestCaseData(Nothing with { ReleaseId = CardWorld.Id(1), Unscheduled = true }, "unscheduled")
            .SetName("Should_RefuseAReleaseAndUnscheduledTogether");
        yield return new TestCaseData(Nothing with { Level = "saga" }, "level").SetName("Should_RefuseAnUnknownLevel");
        yield return new TestCaseData(Nothing with { Priority = ["2"] }, "priority").SetName("Should_RefuseAPriorityByNumber");
    }

    [TestCaseSource(nameof(Refused))]
    public void Should_NameTheFieldToFix(object query, string field)
    {
        var (_, errors) = BoardFilters.Parse((BacklogParameters)query);

        Assert.That(errors?.Keys, Is.EqualTo(new[] { field }));
    }
}
