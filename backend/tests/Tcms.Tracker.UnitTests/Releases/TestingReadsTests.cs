using Tcms.Http.Contract;
using Tcms.Tracker.Agent;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using Tcms.Tracker.UnitTests.Boards;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueView = Tcms.Http.Contract.Issue;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using static Tcms.Tracker.UnitTests.Boards.CardWorld;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>
/// What the reads derive from the verdicts (plan 043 §2): an area's state, a release's figures and the failed mark on a card
/// and for an assistant.
/// </summary>
[TestFixture]
public sealed class TestingReadsTests
{
    private static readonly DateTimeOffset Recorded = Filed.AddHours(1);

    [TestCase(new[] { IssueTestState.PASSED }, false, AreaTestState.TESTED)]
    [TestCase(new[] { IssueTestState.PASSED, IssueTestState.FAILED, IssueTestState.NOT_TESTED }, false, AreaTestState.TESTED)]
    [TestCase(new[] { IssueTestState.PASSED, IssueTestState.TO_TEST }, false, AreaTestState.IN_TEST)]
    [TestCase(new[] { IssueTestState.RETEST }, false, AreaTestState.IN_TEST)]
    [TestCase(new[] { IssueTestState.TO_TEST }, true, AreaTestState.IN_TEST)]
    [TestCase(new[] { IssueTestState.TO_TEST }, false, AreaTestState.TO_DO)]
    [TestCase(new IssueTestState[0], false, AreaTestState.TO_DO)]
    [TestCase(new IssueTestState[0], true, AreaTestState.IN_TEST)]
    public void Should_ReadTheAreaState_When_GivenItsIssuesStatesAndWhetherItWasStarted(
        IssueTestState[] states, bool started, AreaTestState expected) =>
        Assert.That(TestStateRules.AreaStateOf(states, started), Is.EqualTo(expected));

    [Test]
    public void Should_CountEachStateAndNameTheMustTestOnesNotPassedByNumber_When_AReleaseIsCounted()
    {
        IssueForTesting[] issues =
        [
            Counted(10, IssueTestState.TO_TEST, mustTest: true),
            Counted(2, IssueTestState.FAILED, mustTest: true),
            Counted(3, IssueTestState.PASSED, mustTest: true),
            Counted(4, IssueTestState.PASSED),
            Counted(5, IssueTestState.RETEST),
            Counted(6, IssueTestState.RETEST),
            Counted(7, IssueTestState.NOT_TESTED),
            Counted(8, IssueTestState.NOT_TESTED),
            Counted(9, IssueTestState.NOT_TESTED),
            Counted(11, IssueTestState.TO_TEST),
            Counted(12, IssueTestState.TO_TEST),
            Counted(13, IssueTestState.TO_TEST),
        ];

        var testing = TestStateRules.TestingOf(issues);

        Assert.Multiple(() =>
        {
            Assert.That(
                (testing.Passed, testing.Failed, testing.Retest, testing.NotTested, testing.ToTest), Is.EqualTo((2, 1, 2, 3, 4)));
            Assert.That(testing.MustTestBlocking, Is.EqualTo(new[] { "ACME-2", "ACME-10" }));
        });
    }

    [Test]
    public void Should_CountNothing_When_AReleaseHoldsNoIssue()
    {
        var testing = TestStateRules.TestingOf([]);

        Assert.Multiple(() =>
        {
            Assert.That(
                (testing.Passed, testing.Failed, testing.Retest, testing.NotTested, testing.ToTest), Is.EqualTo((0, 0, 0, 0, 0)));
            Assert.That(testing.MustTestBlocking, Is.Empty);
        });
    }

    [Test]
    public void Should_ReadEachListedIssuesStateFromItsVerdictAndStatus_When_TheReleaseIsCounted()
    {
        var world = new CardWorld();
        var untested = world.Add(Story, Done);
        var fixedSince = world.Add(Story, Done, enteredStatus: Recorded.AddMinutes(1));
        var stillFailed = world.Add(Story, Doing);
        var held = new ReleaseIssues([untested, fixedSince, stillFailed], NoTasks);
        var verdicts = new Dictionary<Guid, ReleaseCheckRow>
        {
            [fixedSince.Id] = Verdict(fixedSince, TestVerdictResult.FAIL),
            [stillFailed.Id] = Verdict(stillFailed, TestVerdictResult.FAIL),
        };

        var tested = held.ForTesting(verdicts, Catalogue());

        Assert.That(
            tested.Select(issue => (issue.Id, issue.Key, issue.Number, issue.State)),
            Is.EqualTo(new[]
            {
                (untested.Id, "ACME-1", 1L, IssueTestState.TO_TEST),
                (fixedSince.Id, "ACME-2", 2L, IssueTestState.RETEST),
                (stillFailed.Id, "ACME-3", 3L, IssueTestState.FAILED),
            }));
    }

    [TestCase(false, false, false)]
    [TestCase(true, false, true)]
    [TestCase(false, true, true)]
    public void Should_MakeAStoryMustTest_When_ItOrAListedTaskIs(bool storyMarked, bool taskMarked, bool expected)
    {
        var world = new CardWorld();
        var story = world.Add(Story, Done);
        var plain = world.Add(SubTask, Done, story);
        var task = world.Add(SubTask, Done, story);
        story.MarkMustTest(storyMarked);
        task.MarkMustTest(taskMarked);
        var held = new ReleaseIssues([story], new[] { plain, task }.ToLookup(each => each.ParentId.GetValueOrDefault()));

        var tested = held.ForTesting(new Dictionary<Guid, ReleaseCheckRow>(), Catalogue());

        Assert.Multiple(() =>
        {
            Assert.That(tested.Single().MustTest, Is.EqualTo(expected));
            Assert.That(held.AllIds(), Is.EquivalentTo(new[] { story.Id, plain.Id, task.Id }));
        });
    }

    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.IN_PROGRESS, true)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.NOT_STARTED, true)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.DONE, false)]
    [TestCase(TestVerdictResult.PASS, IssueStatusKind.IN_PROGRESS, false)]
    [TestCase(TestVerdictResult.NOT_TESTED, IssueStatusKind.IN_PROGRESS, false)]
    [TestCase(TestVerdictResult.CLEARED, IssueStatusKind.IN_PROGRESS, false)]
    public void Should_KeepTheFailureShowing_When_ItIsTheNewestVerdictAndTheIssueIsNotDone(
        TestVerdictResult latest, IssueStatusKind kind, bool expected) =>
        Assert.That(TestStateRules.FailureStands(latest, kind), Is.EqualTo(expected));

    [Test]
    public void Should_SayWhereItFailedOnTheCard_When_AFailedIssueIsNotDone()
    {
        var world = new CardWorld();
        var issue = world.Add(Story, Doing);
        world.Verdicts[issue.Id] = new CardVerdict(TestVerdictResult.FAIL, FailedInRelease);

        Assert.That(FailedInOf(world, issue), Is.EqualTo(FailedInRelease));
    }

    [TestCase(TestVerdictResult.FAIL, true)]
    [TestCase(TestVerdictResult.PASS, false)]
    public void Should_LeaveTheCardUnmarked_When_TheIssueIsDoneOrPassed(TestVerdictResult latest, bool done)
    {
        var world = new CardWorld();
        var issue = world.Add(Story, done ? Done : Doing);
        world.Verdicts[issue.Id] = new CardVerdict(latest, FailedInRelease);

        Assert.That(FailedInOf(world, issue), Is.Null);
    }

    [Test]
    public void Should_LeaveTheCardUnmarked_When_NothingWasRecorded()
    {
        var world = new CardWorld();
        var issue = world.Add(Story, Doing);

        Assert.That(FailedInOf(world, issue), Is.Null);
    }

    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.IN_PROGRESS, true)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.DONE, false)]
    [TestCase(TestVerdictResult.PASS, IssueStatusKind.IN_PROGRESS, false)]
    public void Should_TellTheAssistantTheNewestVerdictOnly_When_ItIsAFailureThatStands(
        TestVerdictResult newest, IssueStatusKind kind, bool told)
    {
        var latest = Wire(newest);
        var view = View(kind, [latest, Wire(TestVerdictResult.FAIL)]);

        Assert.That(AgentContextService.FailedVerdictOf(view), Is.EqualTo(told ? latest : null));
    }

    [Test]
    public void Should_TellTheAssistantNothing_When_TheIssueHasNoVerdict() =>
        Assert.That(AgentContextService.FailedVerdictOf(View(IssueStatusKind.IN_PROGRESS, [])), Is.Null);

    [Test]
    public void Should_NameWhoMarkedAndClosedItAndServeItsFigures_When_AReleaseIsViewed()
    {
        var marker = new UserRef(null, "Mara", "mara@acme.test", Id(31));
        var closer = new UserRef(null, "Nils", "nils@acme.test", Id(32));
        var testing = TestStateRules.TestingOf([]);
        var release = ReleaseRow.Create(Id(1), Id(2), Id(3), Id(4), "2.4.0", null, null, Id(5), Filed);
        var everyone = new Dictionary<Guid, UserRef> { [marker.Id] = marker, [closer.Id] = closer };
        SetColumn(release, nameof(ReleaseRow.ProductionAt), Recorded.UtcDateTime);
        SetColumn(release, nameof(ReleaseRow.ProductionBy), marker.Id);
        SetColumn(release, nameof(ReleaseRow.ClosedBy), closer.Id);

        var view = ReleaseService.ViewOf(release, ("Web", 0, 1), everyone, testing);
        var row = ReleaseService.SummaryOf(
            release, ("Web", 0, 1), new ReadinessSummary(null, null, false, 0, 0, 0, 0, default), everyone, testing);

        Assert.Multiple(() =>
        {
            Assert.That((view.ProductionAt, view.ProductionBy, view.ClosedBy), Is.EqualTo((Recorded, marker, closer)));
            Assert.That((row.ProductionAt, row.ProductionBy, row.ClosedBy), Is.EqualTo((Recorded, marker, closer)));
            Assert.That(view.Testing, Is.SameAs(testing));
            Assert.That(row.Testing, Is.SameAs(testing));
        });
    }

    private static ILookup<Guid, IssueRow> NoTasks => Array.Empty<IssueRow>().ToLookup(issue => issue.Id);

    private static FailedIn FailedInRelease => new(Id(40), "Backend", "2.4.0");

    private static IssueForTesting Counted(int number, IssueTestState state, bool mustTest = false) =>
        new(Id(number), $"ACME-{number}", number, state, mustTest);

    private static IssueCatalogue Catalogue() => new(
        new Dictionary<Guid, Persistence.IssueType>(),
        new[]
        {
            IssueStatusRow.Create(Doing, default, default, "Doing", IssueStatusKind.IN_PROGRESS, 1),
            IssueStatusRow.Create(Done, default, default, "Done", IssueStatusKind.DONE, 2),
        }.ToDictionary(status => status.Id));

    private static ReleaseCheckRow Verdict(IssueRow issue, TestVerdictResult result) =>
        ReleaseCheckRow.Verdict(
            Id(500), default, Id(40), issue.Id, new RecordedVerdict(result, null, "why"), null, Reader, Recorded);

    private static FailedIn? FailedInOf(CardWorld world, IssueRow issue) =>
        world.Cards().CardOf(issue, Id(60), Everything).FailedIn;

    private static TestVerdict Wire(TestVerdictResult result) =>
        new([], false, null, null, null, null, Id(70), null, Recorded, new UserRef(null, "Mara", "mara@acme.test", Id(31)), Id(40), result, null, null, null, "Backend", "2.4.0");

    private static IssueView View(IssueStatusKind kind, IReadOnlyList<TestVerdict> verdicts) => new(
        [], false, [], null, null, [], null, null, "acme-3", [], null, default, null, null, null, null, null, null, [], "ACME-3", [], null,
        false, [], [], false, null, null, Priority.MEDIUM, default, "ACME", null, null, [], null, null, null, 3, false, null, null,
        null, new IssueStatusRef(default, kind, "Status", 0, null), default, [], null, null, "A title",
        new IssueTypeRef(true, default, IssueLevel.TASK, "Task"), default, verdicts, []);

    /// <summary>A column only the database or a later write sets (plan 043 B4's steps).</summary>
    private static void SetColumn(ReleaseRow release, string property, object value) =>
        typeof(ReleaseRow).GetProperty(property)!.SetValue(release, value);
}
