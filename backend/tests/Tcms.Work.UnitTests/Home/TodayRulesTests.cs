using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Work.Home;

namespace Tcms.Work.UnitTests.Home;

/// <summary>Spec 051 <c>## The rules → Today</c>: the tiers, the two kinds of testing before the cut, the order and next up.</summary>
[TestFixture]
public sealed class TodayRulesTests
{
    private static readonly Guid Me = new("00000000-0000-0000-0000-000000000001");

    private static readonly Guid Other = new("00000000-0000-0000-0000-000000000002");

    private static readonly Guid ProjectId = new("00000000-0000-0000-0000-000000000010");

    private static readonly Guid ReleaseId = new("00000000-0000-0000-0000-000000000020");

    private static readonly Guid RunId = new("00000000-0000-0000-0000-000000000030");

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Done = Now.AddDays(-3);

    private static readonly DateTimeOffset Failed = Now.AddDays(-1);

    [TestCase(TodayKind.RETEST, 1)]
    [TestCase(TodayKind.CASES_TO_RUN, 1)]
    [TestCase(TodayKind.REVIEW_REQUESTED, 1)]
    [TestCase(TodayKind.RUN_CHECK, 1)]
    [TestCase(TodayKind.RUN_ASSUMPTION, 1)]
    [TestCase(TodayKind.FINDING_QUESTION, 1)]
    [TestCase(TodayKind.REFINEMENT_QUESTION, 1)]
    [TestCase(TodayKind.VERDICT_FAILED, 2)]
    [TestCase(TodayKind.CASES_FAILED, 2)]
    [TestCase(TodayKind.ISSUE_BLOCKED, 2)]
    [TestCase(TodayKind.MERGE_WAITING, 2)]
    [TestCase(TodayKind.FINDING, 2)]
    [TestCase(TodayKind.AI_WAITING, 2)]
    [TestCase(TodayKind.AI_FAILED, 2)]
    [TestCase(TodayKind.CASE_REVIEW, 3)]
    [TestCase(TodayKind.REFINEMENT_ITEMS, 3)]
    [TestCase(TodayKind.AREA_PROPOSED, 3)]
    [TestCase(TodayKind.CASE_PROPOSAL, 3)]
    [TestCase(TodayKind.AREA_UNOWNED, 3)]
    [TestCase(TodayKind.CLOSE_BLOCKED, 3)]
    public void Should_PutTheKindInItsTier_When_Asked(TodayKind kind, int tier) =>
        Assert.That(TodayRules.TierOf(kind), Is.EqualTo(tier));

    [Test]
    public void Should_HoldTwentyKinds_When_TheContractsKindsAreCounted() =>
        Assert.That(Enum.GetValues<TodayKind>(), Has.Length.EqualTo(20));

    [TestCaseSource(nameof(NeedsYouKinds))]
    public void Should_KeepTheKindsName_When_ANeedsYouItemIsTaken(NeedsYouKind kind) =>
        Assert.That(TodayRules.Of(Needs(kind), null).Kind.ToString(), Is.EqualTo(kind.ToString()));

    [Test]
    public void Should_CarryTheItemAndItsRelease_When_ANeedsYouItemNamesOne()
    {
        var needs = new NeedsYouItem(
            count: 3, findingId: Other, issueKey: "ACME-1", NeedsYouKind.AI_WAITING, NeedsYouOwner.ANYONE, ProjectId, "ACME",
            ReleaseId, reviewId: Me, RunId, Done, "Refunds", AiJobWaitingReason.BUDGET_SPENT);

        var item = TodayRules.Of(needs, new TodayRelease(ReleaseId, "Web", "2.4", new DateOnly(2026, 12, 30)));

        Assert.That(
            item,
            Is.EqualTo(new TodayItem(
                casesToRun: null, count: 3, estimatedSec: null, findingId: Other, issueKey: "ACME-1", TodayKind.AI_WAITING,
                NeedsYouOwner.ANYONE, ProjectId, "ACME", ReleaseId, "2.4", reviewId: Me, RunId, Done, "Web",
                new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero), testRunId: null, tier: 2, "Refunds",
                AiJobWaitingReason.BUDGET_SPENT)));
    }

    [Test]
    public void Should_NameNoRelease_When_ANeedsYouItemHasNone()
    {
        var item = TodayRules.Of(Needs(NeedsYouKind.ISSUE_BLOCKED), null);

        Assert.That(
            (item.ReleaseId, item.StackName, item.ReleaseVersion, item.TargetDate),
            Is.EqualTo(((Guid?)null, (string?)null, (string?)null, (DateTimeOffset?)null)));
    }

    [Test]
    public void Should_OfferTheCasesToRun_When_ABuiltIssueIsToTestAndNobodyRanIt()
    {
        var issue = Issue(ProofStateOf.ToTest) with { CasesToRun = 2, EstimatedSec = 300, OpenRunId = RunId };

        var items = TodayRules.Testing(Me, Release(issue), "ACME", Now);

        Assert.That(
            items,
            Is.EqualTo(new[]
            {
                new TodayItem(
                    casesToRun: 2, count: 2, estimatedSec: 300, findingId: null, issueKey: "ACME-1", TodayKind.CASES_TO_RUN,
                    NeedsYouOwner.ANYONE, ProjectId, "ACME", ReleaseId, "2.4", reviewId: null, runId: null, Done, "Web",
                    new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero), testRunId: RunId, tier: 1, "Refunds",
                    waitingReason: null),
            }));
    }

    [Test]
    public void Should_WaitOnTheCaller_When_TheCallerRanOneOfTheCases()
    {
        var issue = Issue(ProofStateOf.ToTest) with { RanBy = [Other, Me] };

        var items = TodayRules.Testing(Me, Release(issue), "ACME", Now);

        Assert.That(items.Select(item => item.Owner), Is.EqualTo(new[] { NeedsYouOwner.YOU }));
    }

    [Test]
    public void Should_LeaveOutTheCasesToRun_When_SomebodyElseRanThem()
    {
        var issue = Issue(ProofStateOf.ToTest) with { RanBy = [Other] };

        Assert.That(TodayRules.Testing(Me, Release(issue), "ACME", Now), Is.Empty);
    }

    [Test]
    public void Should_OfferNoCasesToRun_When_TheIssueIsNotBuilt()
    {
        var issue = Issue(ProofStateOf.ToTest) with { Built = false };

        Assert.That(TodayRules.Testing(Me, Release(issue), "ACME", Now), Is.Empty);
    }

    [TestCase(ProofStateOf.Proven)]
    [TestCase(ProofStateOf.NoCases)]
    public void Should_ListNothing_When_TheIssueHasNothingToRunOrFix(ProofStateOf state) =>
        Assert.That(TodayRules.Testing(Me, Release(Issue(state)), "ACME", Now), Is.Empty);

    [Test]
    public void Should_DateTheCasesToRunNow_When_TheIssueWasNeverDone()
    {
        var issue = Issue(ProofStateOf.ToTest) with { DoneAt = null };

        var items = TodayRules.Testing(Me, Release(issue), "ACME", Now);

        Assert.That(items.Select(item => item.Since), Is.EqualTo(new[] { Now }));
    }

    [Test]
    public void Should_WaitOnTheAssignee_When_ACaseFailed()
    {
        var issue = Issue(ProofStateOf.Failing) with
        {
            AssigneeId = Me,
            CasesFailed = 3,
            CasesToRun = 1,
            EstimatedSec = 60,
            OpenRunId = RunId,
            RanBy = [Other],
        };

        var items = TodayRules.Testing(Me, Release(issue), "ACME", Now);

        Assert.That(
            items,
            Is.EqualTo(new[]
            {
                new TodayItem(
                    casesToRun: null, count: 3, estimatedSec: null, findingId: null, issueKey: "ACME-1", TodayKind.CASES_FAILED,
                    NeedsYouOwner.YOU, ProjectId, "ACME", ReleaseId, "2.4", reviewId: null, runId: null, Failed, "Web",
                    new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero), testRunId: null, tier: 2, "Refunds",
                    waitingReason: null),
            }));
    }

    [Test]
    public void Should_BeAnyones_When_TheFailedIssueHasNoAssignee()
    {
        var items = TodayRules.Testing(Me, Release(Issue(ProofStateOf.Failing)), "ACME", Now);

        Assert.That(items.Select(item => item.Owner), Is.EqualTo(new[] { NeedsYouOwner.ANYONE }));
    }

    [Test]
    public void Should_LeaveOutTheFailedCases_When_TheIssueIsSomebodyElses()
    {
        var issue = Issue(ProofStateOf.Failing) with { AssigneeId = Other };

        Assert.That(TodayRules.Testing(Me, Release(issue), "ACME", Now), Is.Empty);
    }

    [Test]
    public void Should_ListTheFailedCases_When_TheIssueIsNotBuilt()
    {
        var issue = Issue(ProofStateOf.Failing) with { Built = false };

        var items = TodayRules.Testing(Me, Release(issue), "ACME", Now);

        Assert.That(items.Select(item => item.Kind), Is.EqualTo(new[] { TodayKind.CASES_FAILED }));
    }

    [Test]
    public void Should_RankTheLowerTierFirst_When_TheHigherOneHasASoonerDateAndIsOlder()
    {
        var today = TodayRules.Ranked(
        [
            Item("tier 2", tier: 2, target: Now.AddDays(1), since: Now.AddDays(-9)),
            Item("tier 1", tier: 1, target: null, since: Now),
        ]);

        Assert.That(Titles(today), Is.EqualTo(new[] { "tier 1", "tier 2" }));
    }

    [Test]
    public void Should_RankTheSoonestTargetDateFirstAndNoDateLast_When_AgeDisagrees()
    {
        var today = TodayRules.Ranked(
        [
            Item("no date", since: Now.AddDays(-9)),
            Item("later", target: Now.AddDays(30), since: Now.AddDays(-5)),
            Item("soonest", target: Now.AddDays(2), since: Now),
        ]);

        Assert.That(Titles(today), Is.EqualTo(new[] { "soonest", "later", "no date" }));
    }

    [Test]
    public void Should_RankTheOldestFirst_When_TierAndTargetDateAreTheSame()
    {
        var today = TodayRules.Ranked(
        [
            Item("newer", target: Now, since: Now.AddHours(-1), projectKey: "AAA"),
            Item("older", target: Now, since: Now.AddHours(-2), projectKey: "ZZZ"),
        ]);

        Assert.That(Titles(today), Is.EqualTo(new[] { "older", "newer" }));
    }

    [Test]
    public void Should_BreakATieByProjectKindIssueKeyThenTitle_When_TierDateAndAgeAreTheSame()
    {
        var today = TodayRules.Ranked(
        [
            Item("second project", projectKey: "BBB", kind: TodayKind.RETEST, issueKey: "AAA-1"),
            Item("later kind", kind: TodayKind.CASES_TO_RUN, issueKey: "AAA-1"),
            Item("later issue", kind: TodayKind.RETEST, issueKey: "AAA-2"),
            Item("title b", kind: TodayKind.RETEST, issueKey: "AAA-1"),
            Item("title a", kind: TodayKind.RETEST, issueKey: "AAA-1"),
        ]);

        Assert.That(
            Titles(today), Is.EqualTo(new[] { "title a", "title b", "later issue", "later kind", "second project" }));
    }

    [Test]
    public void Should_NameTheCallersFirstAsNext_When_AnOpenItemRanksHigher()
    {
        var today = TodayRules.Ranked(
        [
            Item("open tier 1", tier: 1),
            Item("yours tier 3", tier: 3, owner: NeedsYouOwner.YOU),
            Item("yours tier 2", tier: 2, owner: NeedsYouOwner.YOU),
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(today.NextUp?.Title, Is.EqualTo("yours tier 2"));
            Assert.That(today.Yours.Select(item => item.Title), Is.EqualTo(new[] { "yours tier 3" }));
            Assert.That(today.Open.Select(item => item.Title), Is.EqualTo(new[] { "open tier 1" }));
            Assert.That((today.YoursTotal, today.OpenTotal), Is.EqualTo((2, 1)));
        });
    }

    [Test]
    public void Should_NameTheFirstOpenItemAsNext_When_NothingWaitsOnTheCaller()
    {
        var today = TodayRules.Ranked([Item("second", tier: 2), Item("first", tier: 1)]);

        Assert.Multiple(() =>
        {
            Assert.That(today.NextUp?.Title, Is.EqualTo("first"));
            Assert.That(today.Yours, Is.Empty);
            Assert.That(today.Open.Select(item => item.Title), Is.EqualTo(new[] { "second" }));
            Assert.That((today.YoursTotal, today.OpenTotal), Is.EqualTo((0, 2)));
        });
    }

    [Test]
    public void Should_NameNothingAsNext_When_NothingWaits()
    {
        var today = TodayRules.Ranked([]);

        Assert.Multiple(() =>
        {
            Assert.That(today.NextUp, Is.Null);
            Assert.That(today.Yours, Is.Empty);
            Assert.That(today.Open, Is.Empty);
            Assert.That((today.YoursTotal, today.OpenTotal), Is.EqualTo((0, 0)));
        });
    }

    [Test]
    public void Should_HoldFiftyBesideNextUpAndCountThemAll_When_MoreOfTheCallersWait()
    {
        var items = Enumerable.Range(0, 52)
            .Select(minute => Item($"yours {minute}", since: Now.AddMinutes(minute), owner: NeedsYouOwner.YOU))
            .Concat(Enumerable.Range(0, 51).Select(minute => Item($"open {minute}", since: Now.AddMinutes(minute))));

        var today = TodayRules.Ranked(items);

        Assert.Multiple(() =>
        {
            Assert.That(today.NextUp?.Title, Is.EqualTo("yours 0"));
            Assert.That(today.Yours, Has.Count.EqualTo(50));
            Assert.That((today.Yours[0].Title, today.Yours[^1].Title), Is.EqualTo(("yours 1", "yours 50")));
            Assert.That(today.Open, Has.Count.EqualTo(50));
            Assert.That((today.Open[0].Title, today.Open[^1].Title), Is.EqualTo(("open 0", "open 49")));
            Assert.That((today.YoursTotal, today.OpenTotal), Is.EqualTo((52, 51)));
        });
    }

    [Test]
    public void Should_HoldFiftyOpenBesideNextUp_When_OnlyOpenItemsWait()
    {
        var items = Enumerable.Range(0, 52).Select(minute => Item($"open {minute}", since: Now.AddMinutes(minute)));

        var today = TodayRules.Ranked(items);

        Assert.Multiple(() =>
        {
            Assert.That(today.NextUp?.Title, Is.EqualTo("open 0"));
            Assert.That(today.Open, Has.Count.EqualTo(50));
            Assert.That((today.Open[0].Title, today.Open[^1].Title), Is.EqualTo(("open 1", "open 50")));
            Assert.That(today.OpenTotal, Is.EqualTo(52));
        });
    }

    private static IEnumerable<NeedsYouKind> NeedsYouKinds() => Enum.GetValues<NeedsYouKind>();

    private static NeedsYouItem Needs(NeedsYouKind kind) =>
        new(
            count: 1, findingId: null, issueKey: null, kind, NeedsYouOwner.YOU, ProjectId, "ACME", releaseId: null,
            reviewId: null, runId: null, Done, "Refunds", waitingReason: null);

    private static IssueProof Issue(ProofStateOf state) =>
        new(
            "ACME-1", "Refunds", AssigneeId: null, Built: true, state, CasesToRun: 1, CasesFailed: 1, EstimatedSec: null,
            OpenRunId: null, Done, Failed, RanBy: []);

    private static OpenReleaseProof Release(IssueProof issue) =>
        new(ProjectId, ReleaseId, "Web", "2.4", new DateOnly(2026, 12, 30), [issue]);

    private static TodayItem Item(
        string title,
        int tier = 1,
        DateTimeOffset? target = null,
        DateTimeOffset? since = null,
        string projectKey = "AAA",
        TodayKind kind = TodayKind.RETEST,
        string? issueKey = null,
        NeedsYouOwner owner = NeedsYouOwner.ANYONE) =>
        new(
            casesToRun: null, count: 1, estimatedSec: null, findingId: null, issueKey, kind, owner, ProjectId, projectKey,
            releaseId: null, releaseVersion: null, reviewId: null, runId: null, since ?? Now, stackName: null, target,
            testRunId: null, tier, title, waitingReason: null);

    private static IEnumerable<string> Titles(Today today) =>
        new[] { today.NextUp }.OfType<TodayItem>().Concat(today.Yours).Concat(today.Open).Select(item => item.Title);
}
