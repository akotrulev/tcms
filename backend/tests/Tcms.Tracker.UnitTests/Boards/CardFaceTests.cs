using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using static Tcms.Tracker.UnitTests.Boards.CardWorld;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>What a card face derives from the project's rows.</summary>
[TestFixture]
public sealed class CardFaceTests
{
    private readonly Guid column = Id(50);

    private BoardIssueCard Card(CardWorld world, IssueRow issue, BoardScope? scope = null, Guid? reader = null) =>
        world.Cards(reader).CardOf(issue, column, scope ?? Everything);

    private static IEnumerable<string> MovesOf(BoardIssueCard card) => card.AllowedTransitions.Select(status => status.Name);

    [TestCase(true, 3)]
    [TestCase(false, 0)]
    public void Should_CountTheRefinementItemsThatWait(bool waits, int shown)
    {
        var world = new CardWorld();
        var issue = world.Add(Story);
        if (waits)
        {
            world.RefinementWaiting[issue.Id] = 3;
        }

        Assert.That(Card(world, issue).RefinementWaiting, Is.EqualTo(shown));
    }

    [Test]
    public void Should_OfferEveryWorkflowMoveInStatusOrder_When_NoGuardBinds()
    {
        var world = new CardWorld();
        world.Allow(New, Done);
        world.Allow(New, Doing);
        var issue = world.Add(Story, assignee: Reader);

        Assert.That(MovesOf(Card(world, issue)), Is.EqualTo(new[] { "Doing", "Done" }));
    }

    [TestCase(true, new[] { "Doing" })]
    [TestCase(false, new[] { "Doing", "Done" })]
    public void Should_WithholdDoneFromTheAssigneeAlone_When_TheCloseGuardIsOn(bool readerIsAssignee, string[] offered)
    {
        var world = new CardWorld();
        world.Policy = world.Policy with { ReviewEnabledIssue = true, AuthorMayApproveOwnWork = false };
        world.Allow(New, Doing);
        world.Allow(New, Done);
        var issue = world.Add(Story, assignee: readerIsAssignee ? Reader : Id(21));

        Assert.That(MovesOf(Card(world, issue)), Is.EqualTo(offered));
    }

    [TestCase(9, false, true)]
    [TestCase(10, false, false)]
    [TestCase(9, true, false)]
    public void Should_BeOverdueOnlyWhenPastDueAndUnfinished(int dueDay, bool done, bool overdue)
    {
        var world = new CardWorld();
        var issue = world.Add(Story, done ? Done : New, due: new DateOnly(2026, 7, dueDay));

        Assert.That(Card(world, issue).Overdue, Is.EqualTo(overdue));
    }

    [Test]
    public void Should_NameTheGrandparentAsEpicAndTheParentAsParent_When_TheCardIsASubTasks()
    {
        var world = new CardWorld();
        var epic = world.Add(Epic);
        var story = world.Add(Story, parent: epic);
        var task = world.Add(SubTask, parent: story);

        var card = Card(world, task);

        Assert.That((card.EpicKey, card.ParentKey), Is.EqualTo((epic.IssueKey, story.IssueKey)));
    }

    [Test]
    public void Should_CarryTheRankTextPriorityAssigneeAndCriteria_When_TheRowHoldsThem()
    {
        var world = new CardWorld();
        world.Person(Reader, "Dana");
        var issue = world.Add(Story, assignee: Reader, priority: Priority.HIGH, estimate: 2.5, rank: 1536.5m, criteria: "agreed");

        var card = Card(world, issue);

        Assert.Multiple(() =>
        {
            Assert.That(card.Rank, Is.EqualTo("1536.5"));
            Assert.That(card.Priority, Is.EqualTo(Priority.HIGH));
            Assert.That(card.Assignee?.DisplayName, Is.EqualTo("Dana"));
            Assert.That(card.EstimateHours, Is.EqualTo(2.5));
            Assert.That(card.HasAcceptanceCriteria, Is.True);
            Assert.That(card.ColumnId, Is.EqualTo(column));
        });
    }

    [Test]
    public void Should_CountSubTasksAndTheDoneOnes_When_TheCardHasChildren()
    {
        var world = new CardWorld();
        var story = world.Add(Story);
        world.Add(SubTask, Done, story);
        world.Add(SubTask, parent: story);

        var card = Card(world, story);

        Assert.That((card.SubtaskDone, card.SubtaskTotal), Is.EqualTo((1, 2)));
    }

    [TestCase(true, false, true)]
    [TestCase(false, false, false)]
    [TestCase(true, true, false)]
    public void Should_NudgeTheEpicOnlyWhenItsStoriesAreDoneAndItIsNot(bool storyDone, bool epicDone, bool nudge)
    {
        var world = new CardWorld();
        var epic = world.Add(Epic, epicDone ? Done : New);
        world.Add(Story, storyDone ? Done : Doing, epic);

        Assert.That(Card(world, epic).AllStoriesDone, Is.EqualTo(nudge));
    }

    [Test]
    public void Should_NotNudge_When_TheEpicHasNoStories()
    {
        var world = new CardWorld();
        var epic = world.Add(Epic);

        Assert.That(Card(world, epic).AllStoriesDone, Is.False);
    }

    [Test]
    public void Should_CountOnlyHiddenChildrenUnderTheBoardsThatShowThem()
    {
        var world = new CardWorld();
        var story = world.Add(Story);
        world.Add(SubTask, Doing, story);
        world.Add(SubTask, Done, story);
        var scope = new BoardScope(
            new HashSet<Guid> { New, Doing },
            [
                new BoardReach(Id(60), "QA board", new HashSet<Guid> { Doing, Done }),
                new BoardReach(Id(61), "PM board", new HashSet<Guid> { Blocked }),
            ]);

        var card = Card(world, story, scope);

        Assert.That(card.Elsewhere.Select(reach => (reach.BoardName, reach.Count)), Is.EqualTo(new[] { ("QA board", 1) }));
    }

    [Test]
    public void Should_UnionTheSubtreesCasesAndCountOnlyVerdicts_When_AnEpicIsSummarised()
    {
        var world = new CardWorld();
        var epic = world.Add(Epic);
        var first = world.Add(Story, parent: epic);
        var second = world.Add(Story, parent: epic);
        world.Link(first, Id(70), "PASSED");
        world.Link(first, Id(71), "FAILED");
        world.Link(second, Id(71), "FAILED");
        world.Link(second, Id(72), "BLOCKED");
        world.Link(second, Id(73), "SKIPPED");
        world.Link(second, Id(74), null);

        var summary = Card(world, epic).LinkedCases;

        Assert.That(summary, Is.EqualTo(new LinkedCasesSummary(blocked: 1, failing: 1, notRun: 2, passing: 1, total: 5)));
    }

    [TestCase(true, 1)]
    [TestCase(false, null)]
    public void Should_LendTheParentsCasesToATaskLevelCardAlone(bool subTask, int? total)
    {
        var world = new CardWorld();
        var story = world.Add(Story);
        var child = world.Add(subTask ? SubTask : Story, parent: story);
        world.Link(story, Id(70), "PASSED");

        Assert.That(Card(world, child).LinkedCases?.Total, Is.EqualTo(total));
    }

    [Test]
    public void Should_NameTheStackTheReleaseStateAndTheVersion_When_TheIssueIsIncludedInARelease()
    {
        var world = new CardWorld();
        world.Stack(Id(60), "Backend");
        world.Release(Id(61), "1.1.0");
        var issue = world.Add(Story, Done, release: Id(61), stack: Id(60), included: true);

        var card = Card(world, issue);

        Assert.Multiple(() =>
        {
            Assert.That(card.Stack, Is.EqualTo(new StackRef(Id(60), "Backend")));
            Assert.That(card.ReleaseState, Is.EqualTo(IssueReleaseState.IN));
            Assert.That(card.ReleaseVersion, Is.EqualTo("1.1.0"));
        });
    }

    [Test]
    public void Should_ReadTargeting_When_TheIssueIsInNoReleaseYet()
    {
        var world = new CardWorld();
        world.Stack(Id(60), "Backend");
        world.Release(Id(61), "1.1.0");
        var issue = world.Add(Story, Doing, release: Id(61), stack: Id(60));

        Assert.That(Card(world, issue).ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING));
    }

    [Test]
    public void Should_CarryNoStackNoReleaseAndNoMark_When_TheIssueHasNone()
    {
        var world = new CardWorld();
        var issue = world.Add(Story, Doing);

        var card = Card(world, issue);

        Assert.Multiple(() =>
        {
            Assert.That(card.Stack, Is.Null);
            Assert.That(card.ReleaseState, Is.Null);
            Assert.That(card.ReleaseVersion, Is.Null);
            Assert.That(card.Blocked, Is.Null);
            Assert.That(card.EpicTitle, Is.Null);
        });
    }

    [Test]
    public void Should_CarryTheEpicsTitle_When_TheIssueSitsUnderOne()
    {
        var world = new CardWorld();
        var epic = world.Add(Epic);
        var story = world.Add(Story, parent: epic);

        Assert.That(Card(world, story).EpicTitle, Is.EqualTo(epic.Title));
    }
}
