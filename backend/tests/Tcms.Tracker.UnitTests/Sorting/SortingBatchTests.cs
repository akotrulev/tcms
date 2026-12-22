using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Sorting;
using Tcms.Tracker.UnitTests.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Sorting;

[TestFixture]
public sealed class SortingBatchTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Payments = Guid.Parse("0193f000-0000-7000-8000-0000000b3101");
    private static readonly Guid Web = Guid.Parse("0193f000-0000-7000-8000-0000000b3102");

    private static IssueRow Issue(string? description = null, IReadOnlyList<AcceptanceCriteria>? criteria = null, Guid? stack = null) =>
        IssueRows.Of(
            new IssueEdit("Refunds fail", description, criteria ?? [], Priority.MEDIUM, null, null, null, null, null),
            placement: new IssuePlacement(stack, null, false));

    [TestCase(3999, 3999)]
    [TestCase(4000, 4000)]
    [TestCase(4001, 4000)]
    public void Should_CutTheDescription_When_ItIsLong(int written, int handed) =>
        Assert.That(SortingBatches.Cut(new string('x', written)), Has.Length.EqualTo(handed));

    [Test]
    public void Should_NotSplitASurrogatePair_When_TheCutFallsInsideOne() =>
        Assert.That(SortingBatches.Cut(new string('x', 3999) + "\U0001F600"), Is.EqualTo(new string('x', 3999)));

    [Test]
    public void Should_HaveNoDescription_When_TheIssueHasNone() => Assert.That(SortingBatches.Cut(null), Is.Null);

    [Test]
    public void Should_EchoTheRequestInstant_When_TheIssueWaits()
    {
        var issue = Issue();
        var before = SortingBatches.Revision(issue);
        SortRequest.Mark(issue, null, Now, Substitute.For<IOutbox>());
        var first = SortingBatches.Revision(issue);
        SortRequest.Mark(issue, null, Now.AddSeconds(1), Substitute.For<IOutbox>());

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Empty);
            Assert.That(first, Is.Not.Empty);
            Assert.That(SortingBatches.Revision(issue), Is.Not.EqualTo(first));
        });
    }

    [Test]
    public void Should_HandOutNamesAndCriteriaText_When_AnIssueIsMapped()
    {
        var issue = Issue("Part refunds", [new AcceptanceCriteria(false, Guid.Empty, 0, "A refund succeeds")], Web);

        var handed = SortingBatches.Issue(
            issue, "Story", "Checkout", ["Allow refunds"], [SortingField.SUMMARY],
            new SortingVocabulary(new Dictionary<Guid, string> { [Payments] = "Payments" }, new Dictionary<Guid, string>()),
            new Dictionary<Guid, string> { [Web] = "Web" });

        Assert.Multiple(() =>
        {
            Assert.That(handed.AcceptanceCriteria, Is.EqualTo(new[] { "A refund succeeds" }));
            Assert.That((handed.Type, handed.ParentTitle, handed.Stack), Is.EqualTo(("Story", "Checkout", "Web")));
            Assert.That((handed.Area, handed.Audience, handed.Summary), Is.EqualTo(((string?)null, (string?)null, (string?)null)));
        });
    }

    [Test]
    public void Should_GroupWithoutCaseNewestFirst_When_ProposalsAreListed()
    {
        IssueRow Proposing(string name)
        {
            var issue = Issue();
            issue.Sort(new SortingDecision(null, null, null, null, name, [], []), Guid.Empty, Now);
            return issue;
        }

        var proposals = AreaProposalService.Grouped([Proposing("Refunds"), Proposing("REFUNDS")]);

        Assert.That(proposals.Select(proposal => (proposal.Name, proposal.IssueCount)), Is.EqualTo(new[] { ("Refunds", 2) }));
    }
}
