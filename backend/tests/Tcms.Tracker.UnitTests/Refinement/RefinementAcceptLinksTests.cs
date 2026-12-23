using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Refinement;
using Tcms.Tracker.UnitTests.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ItemRow = Tcms.Tracker.Persistence.RefinementItem;

namespace Tcms.Tracker.UnitTests.Refinement;

/// <summary>Which needs an accept links, and the item's own guard.</summary>
[TestFixture]
public sealed class RefinementAcceptLinksTests
{
    private static readonly Guid Parent = new("00000000-0000-0000-0000-0000000000a0");
    private static readonly Guid Needing = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Needed = new("00000000-0000-0000-0000-000000000002");

    private static IssueRow Issue(long seq, Guid? stack, Guid? parent = null) => IssueRow.Create(
        new Guid((int)seq, 0, 0, new byte[8]), default, default, $"PAY-{seq}", seq, default, default, parent ?? Parent,
        new IssueEdit("Title", null, [], Priority.MEDIUM, null, null, null, null, null),
        new IssuePlacement(stack, null, false), false, default, null, IssueRows.Filed);

    private static ItemRow Item(Guid id, IssueRow? became, params StoredNeed[] needs)
    {
        var item = ItemRow.Propose(
            id, default, default, default, RefinementItemKind.ISSUE, 0, "Title", null, Filings.SubTask.Id, null, "[]",
            RefinementColumns.ToJson(needs));
        if (became is not null)
        {
            item.Accept(default, IssueRows.Filed, became.Id, item.Needs, false);
        }

        return item;
    }

    private static IReadOnlyList<(string, string)> Links(
        IReadOnlyList<ItemRow> items, IReadOnlyList<IssueRow> issues, params IssueRow[] created) =>
        RefinementAcceptRules.Links(
                items, issues.ToDictionary(issue => issue.Id), Parent, created.Select(issue => issue.Id).ToHashSet())
            .Select(link => (link.Needing.IssueKey, link.Needed.IssueKey))
            .ToList();

    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void Should_LinkTwoItems_When_EitherEndIsNew(bool needingNew, bool neededNew)
    {
        var (one, other) = (Issue(5, Filings.Frontend), Issue(6, Filings.Backend));
        IssueRow[] created = [.. needingNew ? new[] { one } : [], .. neededNew ? new[] { other } : []];

        var links = Links([Item(Needing, one, new StoredNeed(Needed, null)), Item(Needed, other)], [one, other], created);

        Assert.That(links, Is.EqualTo(new[] { ("PAY-5", "PAY-6") }));
    }

    [Test]
    public void Should_NotLinkAgain_When_BothEndsAreOlder()
    {
        var (one, other) = (Issue(5, Filings.Frontend), Issue(6, Filings.Backend));

        var links = Links([Item(Needing, one, new StoredNeed(Needed, null)), Item(Needed, other)], [one, other]);

        Assert.That(links, Is.Empty);
    }

    [Test]
    public void Should_DropTheNeed_When_BothEndsAreOfOneStack()
    {
        var (one, other) = (Issue(5, Filings.Backend), Issue(6, Filings.Backend));

        var links = Links([Item(Needing, one, new StoredNeed(Needed, null)), Item(Needed, other)], [one, other], one, other);

        Assert.That(links, Is.Empty);
    }

    [Test]
    public void Should_DropTheNeed_When_TheOtherItemIsNoIssue()
    {
        var one = Issue(5, Filings.Backend);

        var links = Links([Item(Needing, one, new StoredNeed(Needed, null)), Item(Needed, null)], [one], one);

        Assert.That(links, Is.Empty);
    }

    [Test]
    public void Should_DropTheNeed_When_AnEndIsNoLongerLive()
    {
        var (one, gone) = (Issue(5, Filings.Frontend), Issue(6, Filings.Backend));

        var links = Links([Item(Needing, one, new StoredNeed(Needed, null)), Item(Needed, gone)], [one], one, gone);

        Assert.That(links, Is.Empty);
    }

    [Test]
    public void Should_LinkTheChildNamed_When_TheNeedingItemIsNew()
    {
        var (one, child) = (Issue(5, Filings.Frontend), Issue(3, Filings.Backend));

        var links = Links([Item(Needing, one, new StoredNeed(null, "pay-3"))], [one, child], one);

        Assert.That(links, Is.EqualTo(new[] { ("PAY-5", "PAY-3") }));
    }

    [Test]
    public void Should_DropTheNeed_When_TheKeyNamedIsNoChild()
    {
        var (one, elsewhere) = (Issue(5, Filings.Frontend), Issue(3, Filings.Backend, parent: Needed));

        var links = Links([Item(Needing, one, new StoredNeed(null, "PAY-3"))], [one, elsewhere], one);

        Assert.That(links, Is.Empty);
    }

    [Test]
    public void Should_LinkOnce_When_TheSameNeedIsNamedTwice()
    {
        var (one, other) = (Issue(5, Filings.Frontend), Issue(6, Filings.Backend));

        var links = Links(
            [Item(Needing, one, new StoredNeed(Needed, null), new StoredNeed(null, "PAY-6")), Item(Needed, other)],
            [one, other],
            one);

        Assert.That(links, Has.Count.EqualTo(1));
    }

    [Test]
    public void Should_RecordTheDecision_When_AWaitingItemIsAccepted()
    {
        var created = Parent;
        var item = Item(Needing, null);

        item.Accept(Needed, IssueRows.Filed, created, "[]", true);

        Assert.That(
            (item.Status, item.DecidedBy, item.DecidedAt, item.CreatedIssueId, item.Edited),
            Is.EqualTo(("ACCEPTED", (Guid?)Needed, (DateTime?)IssueRows.Filed.UtcDateTime, (Guid?)created, true)));
    }

    [Test]
    public void Should_Throw_When_AnItemThatNoLongerWaitsIsAccepted()
    {
        var item = Item(Needing, Issue(5, null));

        Assert.Throws<InvalidOperationException>(() => item.Accept(default, IssueRows.Filed, null, "[]", false));
    }
}
