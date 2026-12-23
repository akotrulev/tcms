using System.Globalization;
using Tcms.Http.Contract;
using Tcms.Work.Home;

namespace Tcms.Work.UnitTests.Home;

/// <summary>Whose a needs-you item is, why AI work waits and which items the list holds (plan 049 TP-092, TP-093).</summary>
[TestFixture]
public sealed class HomeRulesTests
{
    private static readonly Guid Caller = new("0199b000-0000-7000-8000-000000000001");
    private static readonly Guid Other = new("0199b000-0000-7000-8000-000000000002");
    private static readonly Guid Third = new("0199b000-0000-7000-8000-000000000003");
    private static readonly DateTimeOffset T0 = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private static IEnumerable<TestCaseData> OwnerSets()
    {
        yield return new TestCaseData(Array.Empty<Guid>(), NeedsYouOwner.ANYONE).SetName("{m}(nobody: anyone)");
        yield return new TestCaseData(new[] { Caller }, NeedsYouOwner.YOU).SetName("{m}(the caller: yours)");
        yield return new TestCaseData(new[] { Other }, null).SetName("{m}(another: left out)");
        yield return new TestCaseData(new[] { Other, Caller }, NeedsYouOwner.YOU).SetName("{m}(a set holding the caller: yours)");
        yield return new TestCaseData(new[] { Other, Third }, null).SetName("{m}(a set without the caller: left out)");
    }

    [TestCaseSource(nameof(OwnerSets))]
    public void Should_GiveTheCallerTheirOwn_When_OwnersAreRead(Guid[] owners, NeedsYouOwner? expected) =>
        Assert.That(HomeRules.OwnerOf(Caller, owners), Is.EqualTo(expected));

    [Test]
    public void Should_NameOneOwnerOrNone_When_AnOwnerIsOrIsNotSet()
    {
        Assert.Multiple(() =>
        {
            Assert.That(HomeRules.OwnersOf(Other), Is.EqualTo(new[] { Other }));
            Assert.That(HomeRules.OwnersOf(null), Is.Empty);
        });
    }

    private static IEnumerable<TestCaseData> Runs()
    {
        yield return new TestCaseData(Caller, Other, NeedsYouOwner.YOU).SetName("{m}(the caller owns the part)");
        yield return new TestCaseData(Other, Caller, null).SetName("{m}(another owns the part the caller ran)");
        yield return new TestCaseData(null, Caller, NeedsYouOwner.YOU).SetName("{m}(no owner and the caller started)");
        yield return new TestCaseData(null, Other, null).SetName("{m}(no owner and another started)");
    }

    [TestCaseSource(nameof(Runs))]
    public void Should_FallBackToTheStarter_When_ThePartHasNoOwner(Guid? partOwner, Guid startedBy, NeedsYouOwner? expected) =>
        Assert.That(HomeRules.RunOwnerOf(Caller, partOwner, startedBy), Is.EqualTo(expected));

    private static IEnumerable<TestCaseData> SecondPersons()
    {
        yield return new TestCaseData(Caller, null).SetName("{m}(the assignee: left out)");
        yield return new TestCaseData(Other, NeedsYouOwner.ANYONE).SetName("{m}(somebody else's: anyone)");
        yield return new TestCaseData(null, NeedsYouOwner.ANYONE).SetName("{m}(unassigned: anyone)");
    }

    [TestCaseSource(nameof(SecondPersons))]
    public void Should_LeaveTheAssigneeOut_When_AMergeNeedsASecondPerson(Guid? assignee, NeedsYouOwner? expected) =>
        Assert.That(HomeRules.SecondPersonOwnerOf(Caller, assignee), Is.EqualTo(expected));

    [TestCase(true, NeedsYouOwner.YOU)]
    [TestCase(false, null)]
    public void Should_ShowAProposedAreaToManagersOnly_When_ItWaits(bool manager, NeedsYouOwner? expected) =>
        Assert.That(HomeRules.ProposedAreaOwnerOf(manager), Is.EqualTo(expected));

    private static IEnumerable<TestCaseData> Rounds()
    {
        yield return new TestCaseData(Caller, false, NeedsYouOwner.YOU).SetName("{m}(the caller asked: yours)");
        yield return new TestCaseData(Other, false, null).SetName("{m}(another asked: left out)");
        yield return new TestCaseData(Other, true, NeedsYouOwner.ANYONE).SetName("{m}(the server agent filed: anyone)");
    }

    [TestCaseSource(nameof(Rounds))]
    public void Should_WaitOnWhoeverAsked_When_ARefinementRoundWaits(Guid filedBy, bool byServerAgent, NeedsYouOwner? expected) =>
        Assert.That(HomeRules.RefinementOwnerOf(Caller, filedBy, byServerAgent), Is.EqualTo(expected));

    private static IEnumerable<TestCaseData> Reviewable()
    {
        yield return new TestCaseData(true, Caller, Other, NeedsYouOwner.YOU).SetName("{m}(cut: the caller owns the part)");
        yield return new TestCaseData(true, Other, Caller, null).SetName("{m}(cut: another owns the part the caller is assigned)");
        yield return new TestCaseData(true, null, Caller, NeedsYouOwner.ANYONE).SetName("{m}(cut: the part has no owner: anyone)");
        yield return new TestCaseData(false, null, Caller, NeedsYouOwner.YOU).SetName("{m}(in no cut release: the assignee)");
        yield return new TestCaseData(false, null, Other, null).SetName("{m}(in no cut release: another's)");
        yield return new TestCaseData(false, null, null, NeedsYouOwner.ANYONE).SetName("{m}(in no cut release, unassigned: anyone)");
    }

    [TestCaseSource(nameof(Reviewable))]
    public void Should_WaitOnThePartOwnerOrElseTheAssignee_When_CasesWaitForReview(
        bool inCutRelease, Guid? partOwner, Guid? assignee, NeedsYouOwner? expected) =>
        Assert.That(HomeRules.CaseReviewOwnerOf(Caller, inCutRelease, partOwner, assignee), Is.EqualTo(expected));

    private static IEnumerable<TestCaseData> Unstarted()
    {
        yield return Waiting("a person's job, whatever the agent", false, Agent(), AiJobWaitingReason.NEEDS_A_PERSON);
        yield return Waiting("a person's job with no agent", false, null, AiJobWaitingReason.NEEDS_A_PERSON);
        yield return Waiting("no server agent", true, null, AiJobWaitingReason.NO_SERVER_AGENT);
        yield return Waiting(
            "off before a refused key", true, Agent(enabled: false, keyRefused: true, spent: 1_000),
            AiJobWaitingReason.SERVER_AGENT_OFF);
        yield return Waiting(
            "a refused key before a spent budget", true, Agent(keyRefused: true, spent: 1_000), AiJobWaitingReason.KEY_REFUSED);
        yield return Waiting("the budget spent exactly", true, Agent(spent: 1_000), AiJobWaitingReason.BUDGET_SPENT);
        yield return Waiting("the budget overspent", true, Agent(spent: 1_001), AiJobWaitingReason.BUDGET_SPENT);
        yield return Waiting("one token left: queued", true, Agent(spent: 999), null);
    }

    [TestCaseSource(nameof(Unstarted))]
    public void Should_NameTheFirstReasonThatApplies_When_AJobHasNotStarted(
        bool unattended, object? agent, AiJobWaitingReason? expected) =>
        Assert.That(HomeRules.WaitingReasonOf(unattended, (ServerAgentStanding?)agent), Is.EqualTo(expected));

    [TestCase(AiJobWaitingReason.NEEDS_A_PERSON, false, NeedsYouOwner.YOU)]
    [TestCase(AiJobWaitingReason.NEEDS_A_PERSON, true, NeedsYouOwner.YOU)]
    [TestCase(AiJobWaitingReason.NO_SERVER_AGENT, false, NeedsYouOwner.ANYONE)]
    [TestCase(AiJobWaitingReason.NO_SERVER_AGENT, true, NeedsYouOwner.ANYONE)]
    [TestCase(AiJobWaitingReason.SERVER_AGENT_OFF, true, NeedsYouOwner.ANYONE)]
    [TestCase(AiJobWaitingReason.KEY_REFUSED, true, NeedsYouOwner.YOU)]
    [TestCase(AiJobWaitingReason.KEY_REFUSED, false, NeedsYouOwner.ANYONE)]
    [TestCase(AiJobWaitingReason.BUDGET_SPENT, true, NeedsYouOwner.YOU)]
    [TestCase(AiJobWaitingReason.BUDGET_SPENT, false, NeedsYouOwner.ANYONE)]
    public void Should_GiveWaitingAiWorkToWhoCanResolveIt_When_AReasonHoldsIt(
        AiJobWaitingReason reason, bool manager, NeedsYouOwner expected) =>
        Assert.That(HomeRules.WaitingOwnerOf(reason, manager), Is.EqualTo(expected));

    [Test]
    public void Should_KeepAFailedJobForSevenDays_When_ItIsListed() =>
        Assert.That(HomeRules.FailedAiWorkWindow, Is.EqualTo(TimeSpan.FromDays(7)));

    [TestCase("Payments", 1, "Backend 2.4.0 · Payments")]
    [TestCase("Payments", 2, "Backend 2.4.0 · Payments, part 2")]
    [TestCase(null, 1, "Backend 2.4.0 · No area")]
    public void Should_NameThePartByItsReleaseAndArea_When_AnItemIsAboutAPart(string? area, int part, string expected) =>
        Assert.That(HomeRules.PartTitle("Backend", "2.4.0", area, part), Is.EqualTo(expected));

    [Test]
    public void Should_NameTheReleaseByStackAndVersion_When_AnItemIsAboutARelease() =>
        Assert.That(HomeRules.ReleaseTitle("Web", "1.4.0"), Is.EqualTo("Web 1.4.0"));

    [Test]
    public void Should_ListOldestFirst_When_ItemsArriveInAnyOrder()
    {
        var list = HomeRules.Listed([Item("C", 3), Item("A", 1), Item("B", 2)]);

        Assert.Multiple(() =>
        {
            Assert.That(list.Items.Select(item => item.IssueKey), Is.EqualTo(new[] { "A", "B", "C" }));
            Assert.That(list.Total, Is.EqualTo(3));
        });
    }

    [Test]
    public void Should_OrderByIssueKey_When_ItemsWaitSinceTheSameInstant()
    {
        var list = HomeRules.Listed([Item("B", 0), Item("A", 0)]);

        Assert.That(list.Items.Select(item => item.IssueKey), Is.EqualTo(new[] { "A", "B" }));
    }

    [TestCase(199, 199)]
    [TestCase(200, 200)]
    [TestCase(201, 200)]
    public void Should_KeepTheOldestTwoHundredAndCountThemAll_When_MoreWait(int waiting, int listed)
    {
        var items = Enumerable.Range(0, waiting).Reverse().Select(minute => Item($"K-{minute:D3}", minute)).ToList();

        var list = HomeRules.Listed(items);

        Assert.Multiple(() =>
        {
            Assert.That(list.Items, Has.Count.EqualTo(listed));
            Assert.That(list.Items[0].IssueKey, Is.EqualTo("K-000"), "the oldest is kept");
            Assert.That(list.Items[^1].IssueKey, Is.EqualTo($"K-{listed - 1:D3}"), "the newest go first");
            Assert.That(list.Total, Is.EqualTo(waiting));
        });
    }

    [Test]
    public void Should_ListNothing_When_NothingWaits()
    {
        var list = HomeRules.Listed([]);

        Assert.Multiple(() =>
        {
            Assert.That(list.Items, Is.Empty);
            Assert.That(list.Total, Is.Zero);
        });
    }

    [TestCase(null, HomePeriod._7d)]
    [TestCase("1d", HomePeriod._1d)]
    [TestCase("7d", HomePeriod._7d)]
    [TestCase("30d", HomePeriod._30d)]
    [TestCase("", null)]
    [TestCase("2d", null)]
    [TestCase("7D", null)]
    [TestCase("week", null)]
    public void Should_NameAPeriod_Only_When_SinceIsOneOfTheThreeOrOmitted(string? since, HomePeriod? expected) =>
        Assert.That(HomeRules.PeriodOf(since), Is.EqualTo(expected));

    [TestCase(HomePeriod._1d, "2027-01-20T00:00:00Z")]
    [TestCase(HomePeriod._7d, "2027-01-14T00:00:00Z")]
    [TestCase(HomePeriod._30d, "2026-12-22T00:00:00Z")]
    public void Should_StartThePeriodAt0000Utc_When_TodayIsOneOfItsDays(HomePeriod period, string from)
    {
        var now = new DateTimeOffset(2027, 1, 20, 9, 0, 0, TimeSpan.Zero);

        Assert.That(
            HomeRules.PeriodStart(period, now), Is.EqualTo(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture)));
    }

    [Test]
    public void Should_TakeTheUtcDay_When_NowCarriesAnOffset()
    {
        var now = new DateTimeOffset(2027, 1, 20, 1, 0, 0, TimeSpan.FromHours(3));

        Assert.That(
            HomeRules.PeriodStart(HomePeriod._1d, now),
            Is.EqualTo(new DateTimeOffset(2027, 1, 19, 0, 0, 0, TimeSpan.Zero)));
    }

    [Test]
    public void Should_Refuse_APeriodThatIsNoPeriodOfHome() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => HomeRules.PeriodStart((HomePeriod)9, T0));

    private static ServerAgentStanding Agent(bool enabled = true, bool keyRefused = false, long spent = 0) =>
        new(enabled, keyRefused, spent, MonthlyTokenBudget: 1_000);

    private static TestCaseData Waiting(string name, bool unattended, object? agent, AiJobWaitingReason? expected) =>
        new TestCaseData(unattended, agent, expected).SetName($"{{m}}({name})");

    private static NeedsYouItem Item(string issueKey, int minutesAfter) =>
        new(
            count: 1, findingId: null, issueKey, NeedsYouKind.ISSUE_BLOCKED, NeedsYouOwner.ANYONE, Caller, "PAY",
            releaseId: null, reviewId: null, runId: null, T0.AddMinutes(minutesAfter), "A title", waitingReason: null);
}
