using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using RunRef = Tcms.Tracker.Releases.RunRef;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Releases;

[TestFixture]
public sealed class ReadinessRulesTests
{
    private static readonly DateTime Executed = new(2026, 7, 1, 9, 0, 0, DateTimeKind.Utc);

    private static ScopeRow Row(Guid id, string kind = "DONE", bool included = true, string level = "STORY") =>
        new(id, $"ACME-{id}", "title", First, "Story", level, true, Second, "Status", kind, 1, null, null, null, null, included, null);

    private static VersionResult Result(Guid caseId, string kind, bool pass) => new(caseId, kind, pass, Executed, Third, null);

    private static ReleaseStories Stories(int done, int total) => new(done, 0, total - done, 0, total);

    private static ReleaseTests Ran(params VersionResult[] results) => ReadinessRules.Tests(results.Length, results, null, null, 0);

    private static IReadOnlyList<ReleaseBlocker> BlockersOf(
        ScopeRow row, bool hasRun, IReadOnlyList<Guid> linked, IReadOnlyList<Guid> live, params VersionResult[] results) =>
        ReadinessRules.Blockers(
            [row],
            linked.ToLookup(_ => row.Id),
            live.ToDictionary(id => id, id => new CaseRef(id, $"TC-{id}", "case")),
            results.ToDictionary(result => result.CaseId),
            hasRun);

    [Test]
    public void Should_CallDoneOnlyTheIssuesInTheRelease_When_TheScopeHoldsTargetingOnesToo()
    {
        var stories = ReadinessRules.Stories(
        [
            Row(First),
            Row(Second, "DONE", included: false),
            Row(Third, "IN_PROGRESS", included: false),
            Row(First, "NOT_STARTED", included: false),
            Row(Second, level: "TASK"),
            Row(Third, level: "SPIKE", included: false, kind: "NOT_STARTED"),
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(stories.Total, Is.EqualTo(6), "targeting and in, whatever the type");
            Assert.That(stories.Done, Is.EqualTo(2), "only the two in the release");
            Assert.That(stories.InProgress, Is.EqualTo(2), "targeting and started, the finished one included");
            Assert.That(stories.NotStarted, Is.EqualTo(2));
            Assert.That(stories.ExcludedSpikes, Is.Zero, "no type is left out of the counted set");
        });
    }

    [Test]
    public void Should_LeaveEveryCountAbsent_When_NothingHasRun()
    {
        var tests = ReadinessRules.Tests(2, [], null, null, 0);

        Assert.Multiple(() =>
        {
            Assert.That(tests.HasRun, Is.False);
            Assert.That(tests.LinkedCases, Is.EqualTo(2));
            Assert.That(tests.WithResult, Is.Null);
            Assert.That(tests.Passed, Is.Null);
            Assert.That(tests.Failed, Is.Null);
            Assert.That(tests.Blocked, Is.Null);
            Assert.That(tests.Untested, Is.Null);
        });
    }

    [Test]
    public void Should_ReportTheResultsWithoutAStack_When_NothingHasRunAgainstTheRelease() =>
        Assert.That(ReadinessRules.Tests(1, [], null, null, 3).ResultsWithoutStack, Is.EqualTo(3));

    [Test]
    public void Should_ReportTheResultsWithoutAStack_When_SomeCasesRan() =>
        Assert.That(ReadinessRules.Tests(1, [Result(First, "PASSED", true)], null, null, 2).ResultsWithoutStack, Is.EqualTo(2));

    [Test]
    public void Should_SplitTheResultsAndNameTheRun_When_SomeCasesRan()
    {
        var run = new RunRef(Third, "Regression", Executed, Second);
        var executor = new UserRef(null, "Erin", "erin@example.test", Second);

        var tests = ReadinessRules.Tests(
            4, [Result(First, "PASSED", true), Result(Second, "FAILED", false), Result(Third, "BLOCKED", false)], run, executor, 0);

        Assert.Multiple(() =>
        {
            Assert.That(tests.Passed, Is.EqualTo(1));
            Assert.That(tests.Failed, Is.EqualTo(1));
            Assert.That(tests.Blocked, Is.EqualTo(1));
            Assert.That(tests.Untested, Is.EqualTo(1));
            Assert.That(tests.WithResult, Is.EqualTo(3));
            Assert.That(tests.LatestRunName, Is.EqualTo("Regression"));
            Assert.That(tests.LatestRunId, Is.EqualTo(Third));
            Assert.That(tests.ExecutedBy, Is.EqualTo(executor));
        });
    }

    [TestCase(1, ReleaseVerdict.NOT_TESTED)]
    [TestCase(0, ReleaseVerdict.NOT_READY)]
    public void Should_WaitForARunOrAStory_When_NothingHasRun(int done, ReleaseVerdict expected)
    {
        var verdict = ReadinessRules.Verdict(Stories(done, 1), ReadinessRules.Tests(1, [], null, null, 0));

        Assert.That(verdict, Is.EqualTo(expected));
    }

    [Test]
    public void Should_BeReady_When_EveryStoryIsDoneAndEveryCasePassed()
    {
        var verdict = ReadinessRules.Verdict(Stories(1, 1), Ran(Result(First, "PASSED", true)));

        Assert.That(verdict, Is.EqualTo(ReleaseVerdict.READY));
    }

    [TestCase(0, "PASSED", true, 1)]
    [TestCase(1, "FAILED", false, 1)]
    [TestCase(1, "BLOCKED", false, 1)]
    [TestCase(1, "PASSED", true, 2)]
    public void Should_NotBeReady_When_AnythingIsOutstanding(int done, string kind, bool pass, int linked)
    {
        var tests = ReadinessRules.Tests(linked, [Result(First, kind, pass)], null, null, 0);

        var verdict = ReadinessRules.Verdict(Stories(done, 1), tests);

        Assert.That(verdict, Is.EqualTo(ReleaseVerdict.NOT_READY));
    }

    [Test]
    public void Should_NotBlock_When_ADoneStorysCasesAllPassed()
    {
        var blockers = BlockersOf(Row(First), true, [Second], [Second], Result(Second, "PASSED", true));

        Assert.That(blockers, Is.Empty);
    }

    [Test]
    public void Should_BlockAnIssueNotYetInTheRelease_When_ItsCasesAllPassed()
    {
        var blockers = BlockersOf(Row(First, "DONE", included: false), true, [Second], [Second], Result(Second, "PASSED", true));

        Assert.That(blockers.Select(blocker => blocker.Key), Is.EqualTo(new[] { $"ACME-{First}" }));
    }

    [Test]
    public void Should_NotBlockADoneStory_When_NothingHasRunAtAll()
    {
        var blockers = BlockersOf(Row(First), false, [Second], [Second]);

        Assert.That(blockers, Is.Empty);
    }

    [TestCase("FAILED", 1, 0)]
    [TestCase("BLOCKED", 0, 1)]
    public void Should_BlockADoneStory_When_ACaseDidNotPass(string kind, int failed, int blocked)
    {
        var blocker = BlockersOf(Row(First), true, [Second], [Second], Result(Second, kind, false)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(blocker.CasesFailed, Is.EqualTo(failed));
            Assert.That(blocker.CasesBlocked, Is.EqualTo(blocked));
            Assert.That(blocker.FailedCaseKeys.Count, Is.EqualTo(failed));
        });
    }

    [Test]
    public void Should_BlockADoneStory_When_ACaseIsUntestedAndOthersHaveRun()
    {
        var blocker = BlockersOf(Row(First), true, [Second], [Second]).Single();

        Assert.That(blocker.CasesUntested, Is.EqualTo(1));
    }

    [Test]
    public void Should_NotCountADeletedCase_When_ItsLinkRemains()
    {
        var blocker = BlockersOf(Row(First, "IN_PROGRESS", included: false), false, [Second, Third], [Second]).Single();

        Assert.That(blocker.CasesUntested, Is.EqualTo(1));
    }

    [Test]
    public void Should_LeaveAnEpicWithNoChildrenWithoutAPercentage_When_Computed()
    {
        var percentages = ReadinessRules.Percentages(
            [First, Second], [new EpicChild(First, true, "DONE", null), new EpicChild(First, true, "NOT_STARTED", null)]);

        Assert.Multiple(() =>
        {
            Assert.That(percentages[First], Is.EqualTo(50));
            Assert.That(percentages[Second], Is.Null);
        });
    }
}
