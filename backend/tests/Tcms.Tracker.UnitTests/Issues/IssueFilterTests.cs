using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>The work table's filters, each over the same three rows.</summary>
[TestFixture]
public sealed class IssueFilterTests
{
    private static readonly Guid Story = new("2f000000-0000-4000-8000-0000000000a1");
    private static readonly Guid Bug = new("2f000000-0000-4000-8000-0000000000a2");
    private static readonly Guid Open = new("2f000000-0000-4000-8000-0000000000a3");
    private static readonly Guid Closed = new("2f000000-0000-4000-8000-0000000000a4");
    private static readonly Guid Epic = new("2f000000-0000-4000-8000-0000000000a5");
    private static readonly Guid Ada = new("2f000000-0000-4000-8000-0000000000a6");

    private static readonly IssueFilter None = new(null, null, null, [], [], false, null, null, null, null);

    private static IssueRow Row(long seq, Guid typeId, Guid statusId, Guid? parentId, Guid? assignee, bool eligible) =>
        IssueRow.Create(
            default, default, default, $"ACME-{seq}", seq, typeId, statusId, parentId,
            new IssueEdit("t", null, [], Priority.MEDIUM, null, null, null, null, assignee), IssuePlacement.None, eligible, default, null,
            IssueRows.Filed);

    private static readonly IReadOnlyList<IssueRow> Rows =
    [
        Row(1, Story, Open, Epic, Ada, true),
        Row(2, Bug, Closed, null, null, false),
        Row(3, Story, Closed, null, Ada, false),
    ];

    private static IEnumerable<long> Matching(IssueFilter filter, IReadOnlyList<Guid>? types = null, Guid? parent = null) =>
        Rows.AsQueryable().Filtered(default, filter, types, parent).Select(row => row.KeySeq).ToList();

    [Test]
    public void Should_KeepEveryRow_When_NothingNarrows() => Assert.That(Matching(None), Is.EqualTo(new long[] { 1, 2, 3 }));

    [Test]
    public void Should_KeepTheLevelsTypes_When_ALevelIsAsked() =>
        Assert.That(Matching(None, types: [Bug]), Is.EqualTo(new long[] { 2 }));

    [Test]
    public void Should_KeepTheParentsChildren_When_AParentIsAsked() =>
        Assert.That(Matching(None, parent: Epic), Is.EqualTo(new long[] { 1 }));

    [Test]
    public void Should_KeepTheRoots_When_UnparentedIsAsked() =>
        Assert.That(Matching(None with { Unparented = true }), Is.EqualTo(new long[] { 2, 3 }));

    [Test]
    public void Should_KeepTheNamedStatuses_When_StatusesAreAsked() =>
        Assert.That(Matching(None with { StatusIds = [Closed] }), Is.EqualTo(new long[] { 2, 3 }));

    [Test]
    public void Should_DropTheUnassigned_When_AnAssigneeIsAsked() =>
        Assert.That(Matching(None with { AssigneeIds = [Ada] }), Is.EqualTo(new long[] { 1, 3 }));

    [TestCase(true, new long[] { 1 })]
    [TestCase(false, new long[] { 2, 3 })]
    public void Should_FilterBothWays_When_AgentEligibilityIsAsked(bool eligible, long[] expected) =>
        Assert.That(Matching(None with { AgentEligible = eligible }), Is.EqualTo(expected));
}
