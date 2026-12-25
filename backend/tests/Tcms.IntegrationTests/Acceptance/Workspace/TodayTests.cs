using System.Globalization;
using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Workspace;

/// <summary>
/// <c>getToday</c> (spec <c>docs/specs/2026-12-25-sprint-and-testing-workspace-design.md</c>, <c>## The rules</c> → Today, AC2–AC6 and
/// AC27): the two kinds of testing before the cut and whom each waits on, next up, the order, the two lists and who reads them.
/// </summary>
[TestFixture]
public sealed class TodayTests : TodayTest
{
    [Test, Category("AC4")]
    public async Task Should_ListAStoryToTestAsAnyones_When_NobodyHasRunItsCasesForTheRelease()
    {
        var full = await TodayCaseAsync("Refund a card payment in full", 120);
        var partial = await TodayCaseAsync("Refund part of a payment", 180);
        var key = await TodayStoryAsync("Refund search", TodayDaysAgo(3), full, partial);

        var milo = await TodayReadAsync(World.Member);
        var nora = await TodayReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(
                milo.All().Select(item => (item.Kind, item.Owner, item.IssueKey, item.Title, item.Tier, item.Count)),
                Is.EqualTo(new[] { (TodayKind.CASES_TO_RUN, NeedsYouOwner.ANYONE, (string?)key, "Refund search", 1, 2) }),
                "Milo's Today");
            Assert.That(
                milo.All().Select(item => (item.ProjectId, item.ProjectKey, item.ReleaseId, item.StackName, item.ReleaseVersion)),
                Is.EqualTo(new[] { (World.Project, "STK", (Guid?)Release, (string?)"Backend", (string?)"2.4.0") }),
                "where it is");
            Assert.That(
                milo.All().Select(item => (item.CasesToRun, item.EstimatedSec, item.TestRunId, item.TargetDate)),
                Is.EqualTo(new[] { ((int?)2, (int?)300, (Guid?)null, (DateTimeOffset?)null) }),
                "what running it takes");
            Assert.That(milo.All().Select(item => item.Since), Is.EqualTo(new[] { TodayDaysAgo(3) }), "since it was done");
            Assert.That(
                nora.All().Select(item => (item.Owner, item.IssueKey)),
                Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, (string?)key) }),
                "Nora's Today");
        });
    }

    [Test, Category("AC4")]
    public async Task Should_DateTheStoryFromItsSecondDone_When_ItWasReopenedTwiceAndIsStillBuilt()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var key = await TaskInAsync(Backend, "Refund search", Payments);
        await ReleaseCaseLinkAsync(key, full);
        await TodayMovedToDoneAsync(key, TodayDaysAgo(5));
        await VerdictMoveAsync(key, IssueStatusRole.WORKING);
        await TodayMovedToDoneAsync(key, TodayDaysAgo(2));
        await VerdictMoveAsync(key, IssueStatusRole.WORKING);
        await TodayReopenedButBuiltAsync(key, firstDoneAt: TodayDaysAgo(5));

        var milo = await TodayReadAsync(World.Member);

        Assert.That(
            milo.All().Select(item => (item.Kind, item.IssueKey, item.Since)),
            Is.EqualTo(new[] { (TodayKind.CASES_TO_RUN, (string?)key, TodayDaysAgo(2)) }));
    }

    [Test, Category("AC4")]
    public async Task Should_GiveNoEstimate_When_OneCaseToRunHasNone()
    {
        var estimated = await TodayCaseAsync("Refund a card payment in full", 120);
        var unestimated = await TodayCaseAsync("Refund part of a payment");
        await TodayStoryAsync("Refund search", TodayDaysAgo(3), estimated, unestimated);

        var milo = await TodayReadAsync(World.Member);

        Assert.That(
            milo.All().Select(item => (item.CasesToRun, item.EstimatedSec)),
            Is.EqualTo(new[] { ((int?)2, (int?)null) }));
    }

    [Test, Category("AC4")]
    public async Task Should_ListTheStoryOnlyForWhoeverRanOneOfItsCases_When_TheRestAreStillToRun()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var partial = await TodayCaseAsync("Refund part of a payment");
        var key = await TodayStoryAsync("Refund search", TodayDaysAgo(3), full, partial);
        var run = await TodayRunAsync(Nora, "2.4.0", full, partial);
        await TodayRecordAsync(Nora, run, full, "PASSED");

        var nora = await TodayReadAsync(Nora);
        var milo = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(
                nora.All().Select(item => (item.Kind, item.Owner, item.IssueKey, item.Count, item.CasesToRun, item.TestRunId)),
                Is.EqualTo(new[]
                {
                    (TodayKind.CASES_TO_RUN, NeedsYouOwner.YOU, (string?)key, 1, (int?)1, (Guid?)run.Id),
                }),
                "Nora, who ran one");
            Assert.That((nora.YoursTotal, nora.OpenTotal), Is.EqualTo((1, 0)), "Nora's totals");
            Assert.That(milo.All(), Is.Empty, "Milo, a third person");
            Assert.That((milo.YoursTotal, milo.OpenTotal), Is.EqualTo((0, 0)), "Milo's totals");
        });
    }

    [Test, Category("AC4")]
    public async Task Should_StayOpenToAnyone_When_TheCaseWasRunOnlyForAnotherRelease()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var key = await TodayStoryAsync("Refund search", TodayDaysAgo(3), full);
        var run = await TodayRunAsync(Nora, "2.3.0", full);
        await TodayRecordAsync(Nora, run, full, "PASSED");

        var milo = await TodayReadAsync(World.Member);

        Assert.That(
            milo.All().Select(item => (item.Kind, item.Owner, item.IssueKey, item.CasesToRun)),
            Is.EqualTo(new[] { (TodayKind.CASES_TO_RUN, NeedsYouOwner.ANYONE, (string?)key, (int?)1) }));
    }

    [Test, Category("AC4")]
    public async Task Should_NameTheUnfinishedRun_When_ItHoldsEveryCaseToRun()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var partial = await TodayCaseAsync("Refund part of a payment");
        await TodayStoryAsync("Refund search", TodayDaysAgo(3), full, partial);
        var run = await TodayRunAsync(World.Member, "2.4.0", full, partial);

        var nora = await TodayReadAsync(Nora);

        Assert.That(
            nora.All().Select(item => (item.Owner, item.TestRunId)),
            Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, (Guid?)run.Id) }));
    }

    [Test, Category("AC4")]
    public async Task Should_NameNoRun_When_TheUnfinishedRunLacksACaseToRun()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var partial = await TodayCaseAsync("Refund part of a payment");
        await TodayStoryAsync("Refund search", TodayDaysAgo(3), full, partial);
        await TodayRunAsync(World.Member, "2.4.0", full);

        var nora = await TodayReadAsync(Nora);

        Assert.That(nora.All().Select(item => (item.CasesToRun, item.TestRunId)), Is.EqualTo(new[] { ((int?)2, (Guid?)null) }));
    }

    [Test, Category("AC4")]
    public async Task Should_OfferNothingToRun_When_TheStoryIsNotBuiltHasNoCaseOrIsProven()
    {
        var passed = await TodayCaseAsync("Refund a card payment in full");
        var unbuilt = await TodayCaseAsync("Export payments as CSV");
        var waiting = await TodayCaseAsync("Filter refunds by date");
        await TodayStoryAsync("Proven story", TodayDaysAgo(3), passed);
        await TodayStoryAsync("Story without a case", TodayDaysAgo(3));
        await TodayTargetingAsync("Story not built", unbuilt);
        var control = await TodayStoryAsync("Story to test", TodayDaysAgo(3), waiting);
        var run = await TodayRunAsync(World.Member, "2.4.0", passed);
        await TodayRecordAsync(World.Member, run, passed, "PASSED");

        var nora = await TodayReadAsync(Nora);

        Assert.That(
            nora.All().Select(item => (item.Kind, item.IssueKey)),
            Is.EqualTo(new[] { (TodayKind.CASES_TO_RUN, (string?)control) }));
    }

    [Test, Category("AC5")]
    public async Task Should_WaitOnTheAssigneeOrAnyone_When_ACaseOfTheStoryFailed()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var export = await TodayCaseAsync("Export payments as CSV");
        var assigned = await TodayStoryAsync("Refund search", TodayDaysAgo(5), full);
        var unassigned = await TodayStoryAsync("Payment export", TodayDaysAgo(5), export);
        await TodayAssignAsync(assigned, World.Member.Id);
        var run = await TodayRunAsync(Nora, "2.4.0", full, export);
        await TodayRecordAsync(Nora, run, full, "FAILED");
        await TodayRecordAsync(Nora, run, export, "FAILED");
        await TodayExecutedAtAsync(run, full, TodayDaysAgo(1));
        await TodayExecutedAtAsync(run, export, TodayDaysAgo(2));

        var milo = await TodayReadAsync(World.Member);
        var nora = await TodayReadAsync(Nora);

        Assert.Multiple(() =>
        {
            Assert.That(
                milo.All().Select(item => (item.Kind, item.Owner, item.IssueKey, item.Tier, item.Count, item.Since)),
                Is.EqualTo(new[]
                {
                    (TodayKind.CASES_FAILED, NeedsYouOwner.YOU, (string?)assigned, 2, 1, TodayDaysAgo(1)),
                    (TodayKind.CASES_FAILED, NeedsYouOwner.ANYONE, unassigned, 2, 1, TodayDaysAgo(2)),
                }),
                "Milo, the assignee of one");
            Assert.That(
                milo.All().Select(item => (item.ReleaseId, item.StackName, item.ReleaseVersion)),
                Is.All.EqualTo(((Guid?)Release, (string?)"Backend", (string?)"2.4.0")),
                "where they are");
            Assert.That(
                milo.All().Select(item => (item.CasesToRun, item.EstimatedSec, item.TestRunId)),
                Is.All.EqualTo(((int?)null, (int?)null, (Guid?)null)),
                "nothing to run is said of a failed case");
            Assert.That(
                nora.All().Select(item => (item.Kind, item.Owner, item.IssueKey)),
                Is.EqualTo(new[] { (TodayKind.CASES_FAILED, NeedsYouOwner.ANYONE, (string?)unassigned) }),
                "Nora, who ran them");
        });
    }

    [Test, Category("AC5")]
    public async Task Should_CountTheFailedCasesSinceTheNewestFailure_When_TwoCasesFailed()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var partial = await TodayCaseAsync("Refund part of a payment");
        await TodayStoryAsync("Refund search", TodayDaysAgo(5), full, partial);
        var run = await TodayRunAsync(Nora, "2.4.0", full, partial);
        await TodayRecordAsync(Nora, run, full, "FAILED");
        await TodayRecordAsync(Nora, run, partial, "FAILED");
        await TodayExecutedAtAsync(run, full, TodayDaysAgo(2));
        await TodayExecutedAtAsync(run, partial, TodayDaysAgo(1));

        var milo = await TodayReadAsync(World.Member);

        Assert.That(
            milo.All().Select(item => (item.Kind, item.Count, item.Since)),
            Is.EqualTo(new[] { (TodayKind.CASES_FAILED, 2, TodayDaysAgo(1)) }));
    }

    [Test, Category("AC5")]
    public async Task Should_ReadReadyToTestForWhoeverRanIt_When_TheFailedStoryIsDoneAgain()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var key = await TodayStoryAsync("Refund search", TodayDaysAgo(5), full);
        await TodayAssignAsync(key, World.Member.Id);
        var run = await TodayRunAsync(Nora, "2.4.0", full);
        await TodayRecordAsync(Nora, run, full, "FAILED");
        await TodayExecutedAtAsync(run, full, TodayDaysAgo(2));
        var before = await TodayReadAsync(World.Member);

        await TodayDoneAtAsync(key, TodayDaysAgo(1));
        var nora = await TodayReadAsync(Nora);
        var milo = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(
                before.All().Select(item => (item.Kind, item.Owner, item.IssueKey)),
                Is.EqualTo(new[] { (TodayKind.CASES_FAILED, NeedsYouOwner.YOU, (string?)key) }),
                "Milo, while it fails");
            Assert.That(
                nora.All().Select(item => (item.Kind, item.Owner, item.IssueKey, item.CasesToRun, item.Since)),
                Is.EqualTo(new[] { (TodayKind.CASES_TO_RUN, NeedsYouOwner.YOU, (string?)key, (int?)1, TodayDaysAgo(1)) }),
                "Nora, once it is done again");
            Assert.That(milo.All(), Is.Empty, "Milo, once it is done again");
        });
    }

    [Test, Category("AC6")]
    public async Task Should_DropTheStory_When_EveryCaseToRunHasPassed()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var key = await TodayStoryAsync("Refund search", TodayDaysAgo(3), full);
        var before = await TodayReadAsync(World.Member);

        var run = await TodayRunAsync(World.Member, "2.4.0", full);
        await TodayRecordAsync(World.Member, run, full, "PASSED");
        var after = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(before.All().Select(item => item.IssueKey), Is.EqualTo(new[] { key }), "to test");
            Assert.That(after.All(), Is.Empty, "passed");
            Assert.That((after.YoursTotal, after.OpenTotal), Is.EqualTo((0, 0)), "the totals follow");
        });
    }

    [Test, Category("AC6")]
    public async Task Should_DropTheFailedStory_When_TheCasePassesInAFurtherRun()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var key = await TodayStoryAsync("Refund search", TodayDaysAgo(5), full);
        var first = await TodayRunAsync(Nora, "2.4.0", full);
        await TodayRecordAsync(Nora, first, full, "FAILED");
        await TodayExecutedAtAsync(first, full, TodayDaysAgo(2));
        var before = await TodayReadAsync(World.Member);

        var second = await TodayRunAsync(Nora, "2.4.0", full);
        await TodayRecordAsync(Nora, second, full, "PASSED");
        var after = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(
                before.All().Select(item => (item.Kind, item.IssueKey)),
                Is.EqualTo(new[] { (TodayKind.CASES_FAILED, (string?)key) }),
                "failing");
            Assert.That(after.All(), Is.Empty, "passed");
        });
    }

    [Test, Category("AC6")]
    public async Task Should_ListNothingOfAProject_When_ItIsArchived()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var key = await TodayStoryAsync("Refund search", TodayDaysAgo(3), full);
        var before = await TodayReadAsync(World.Member);

        await TodayArchiveAsync(World.Project);
        var after = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(before.All().Select(item => item.IssueKey), Is.EqualTo(new[] { key }), "before");
            Assert.That(after.All(), Is.Empty, "archived");
        });
    }

    [Test, Category("AC6"), Category("AC27")]
    public async Task Should_ListNothingOfAProject_When_TheCallerHoldsNoRoleOnIt()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        await TodayStoryAsync("Refund search", TodayDaysAgo(3), full);
        var olga = await ReleaseCaseOtherProjectMemberAsync();

        var read = await TodayReadAsync(olga);

        Assert.Multiple(() =>
        {
            Assert.That(read.All(), Is.Empty);
            Assert.That((read.YoursTotal, read.OpenTotal), Is.EqualTo((0, 0)));
        });
    }

    [Test, Category("AC6")]
    public async Task Should_ListOnlyThatProject_When_OneIsNamed()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var story = await TodayStoryAsync("Refund search", TodayDaysAgo(3), full);
        var blocked = await TodayBlockedAsync(World.OtherProject, "Blocked elsewhere", World.Member.Id, TodayDaysAgo(2));

        var here = await TodayReadAsync(World.Member, World.Project);
        var there = await TodayReadAsync(World.Member, World.OtherProject);

        Assert.Multiple(() =>
        {
            Assert.That(here.All().Select(item => item.IssueKey), Is.EqualTo(new[] { story }), "this project");
            Assert.That(there.All().Select(item => item.IssueKey), Is.EqualTo(new[] { blocked }), "the other project");
        });
    }

    [Test, Category("AC2"), Category("AC3")]
    public async Task Should_NameTheCallersOwnItemAsNext_When_AnOpenItemRanksAboveIt()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var story = await TodayStoryAsync("Refund search", TodayDaysAgo(3), full);
        var blocked = await TodayBlockedAsync(World.Project, "Blocked card", World.Member.Id, TodayDaysAgo(1));

        var milo = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That((milo.NextUp?.Kind, milo.NextUp?.IssueKey), Is.EqualTo(((TodayKind?)TodayKind.ISSUE_BLOCKED, blocked)));
            Assert.That(milo.Yours, Is.Empty, "next up is not listed again");
            Assert.That(milo.Open.Select(item => item.IssueKey), Is.EqualTo(new[] { story }), "open to anyone");
            Assert.That((milo.YoursTotal, milo.OpenTotal), Is.EqualTo((1, 1)), "the totals count next up");
        });
    }

    [Test, Category("AC2"), Category("AC3")]
    public async Task Should_NameTheOldestOpenItemAsNext_When_NothingWaitsOnTheCaller()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var export = await TodayCaseAsync("Export payments as CSV");
        var newer = await TodayStoryAsync("Refund search", TodayDaysAgo(2), full);
        var older = await TodayStoryAsync("Payment export", TodayDaysAgo(4), export);

        var milo = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(milo.NextUp?.IssueKey, Is.EqualTo(older));
            Assert.That(milo.Yours, Is.Empty);
            Assert.That(milo.Open.Select(item => item.IssueKey), Is.EqualTo(new[] { newer }));
            Assert.That((milo.YoursTotal, milo.OpenTotal), Is.EqualTo((0, 2)));
        });
    }

    [Test, Category("AC2")]
    public async Task Should_NameNothingAsNext_When_NothingWaits()
    {
        var milo = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(milo.NextUp, Is.Null);
            Assert.That(milo.Yours, Is.Empty);
            Assert.That(milo.Open, Is.Empty);
            Assert.That((milo.YoursTotal, milo.OpenTotal), Is.EqualTo((0, 0)));
        });
    }

    [Test, Category("AC3")]
    public async Task Should_RankByTierBeforeAge_When_TheOldestItemIsInTheLowestTier()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var export = await TodayCaseAsync("Export payments as CSV");
        var toTest = await TodayStoryAsync("Refund search", TodayDaysAgo(1), full);
        var failing = await TodayStoryAsync("Payment export", TodayDaysAgo(6), export);
        var run = await TodayRunAsync(Nora, "2.4.0", export);
        await TodayRecordAsync(Nora, run, export, "FAILED");
        await TodayExecutedAtAsync(run, export, TodayDaysAgo(5));
        await TodayUnownedPartAsync(TodayDaysAgo(9));

        var milo = await TodayReadAsync(World.Member);

        Assert.That(
            milo.All().Select(item => (item.Tier, item.Kind, item.IssueKey)),
            Is.EqualTo(new[]
            {
                (1, TodayKind.CASES_TO_RUN, (string?)toTest),
                (2, TodayKind.CASES_FAILED, failing),
                (3, TodayKind.AREA_UNOWNED, null),
            }));
    }

    [Test, Category("AC3")]
    public async Task Should_RankWhatSomebodyWaitsOnFirst_When_TheCallersStuckWorkIsOlder()
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var partial = await TodayCaseAsync("Refund part of a payment");
        var story = await TodayStoryAsync("Refund search", TodayDaysAgo(1), full, partial);
        var run = await TodayRunAsync(World.Member, "2.4.0", full, partial);
        await TodayRecordAsync(World.Member, run, full, "PASSED");
        var blocked = await TodayBlockedAsync(World.Project, "Blocked card", World.Member.Id, TodayDaysAgo(8));

        var milo = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(milo.NextUp?.IssueKey, Is.EqualTo(story), "next up");
            Assert.That(milo.Yours.Select(item => item.IssueKey), Is.EqualTo(new[] { blocked }), "then the stuck work");
        });
    }

    [Test, Category("AC3")]
    public async Task Should_RankTheNearestTargetDateFirstAndNoDateLast_When_AgeDisagrees()
    {
        var web = await Flow.StackAsync("Web", "3.1.0", new DateOnly(2026, 12, 30));
        var mobile = await Flow.StackAsync("Mobile", "5.0.0", new DateOnly(2027, 1, 30));
        var full = await TodayCaseAsync("Refund a card payment in full");
        var export = await TodayCaseAsync("Export payments as CSV");
        var filter = await TodayCaseAsync("Filter refunds by date");
        var undated = await TodayStoryAsync("No target date", TodayDaysAgo(9), full);
        var later = await TodayStoryInAsync(mobile, "Later target date", TodayDaysAgo(5), export);
        var soonest = await TodayStoryInAsync(web, "Nearest target date", TodayDaysAgo(1), filter);

        var milo = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(milo.All().Select(item => item.IssueKey), Is.EqualTo(new[] { soonest, later, undated }), "the order");
            Assert.That(
                milo.All().Select(item => (item.StackName, item.ReleaseVersion)),
                Is.EqualTo(new[] { ((string?)"Web", (string?)"3.1.0"), ("Mobile", "5.0.0"), ("Backend", "2.4.0") }),
                "the releases");
            Assert.That(
                milo.All().Select(item => item.TargetDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                Is.EqualTo(new[] { "2026-12-30", "2027-01-30", null }),
                "the target dates");
        });
    }

    [Test, Category("AC3")]
    public async Task Should_NameTheReleaseOfAnEarlierKind_When_ItsItemNamesOne()
    {
        var key = await VerdictDoneAsync("Import supplier invoices", Payments);
        await CutAsync(Release);
        await TodayTargetDateAsync(Release, new DateOnly(2026, 12, 30));
        await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed("The total is wrong."), Cancellation);
        await TodayBlockedAsync(World.Project, "Blocked card", World.Member.Id, TodayDaysAgo(1));

        var milo = await TodayReadAsync(World.Member);

        Assert.Multiple(() =>
        {
            Assert.That(
                milo.Of(TodayKind.VERDICT_FAILED).Select(item => (item.Tier, item.ReleaseId, item.StackName, item.ReleaseVersion)),
                Is.EqualTo(new[] { (2, (Guid?)Release, (string?)"Backend", (string?)"2.4.0") }),
                "the failed verdict");
            Assert.That(
                milo.Of(TodayKind.VERDICT_FAILED)
                    .Select(item => item.TargetDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                Is.EqualTo(new[] { "2026-12-30" }),
                "its target date");
            Assert.That(
                milo.Of(TodayKind.ISSUE_BLOCKED)
                    .Select(item => (item.ReleaseId, item.StackName, item.ReleaseVersion, item.TargetDate)),
                Is.EqualTo(new[] { ((Guid?)null, (string?)null, (string?)null, (DateTimeOffset?)null) }),
                "an item of no release");
        });
    }

    [TestCase("assistant"), TestCase("token")]
    [Category("AC27")]
    public async Task Should_AnswerTheCallersList_When_ACredentialThatReadsTheProjectAsks(string kind)
    {
        var full = await TodayCaseAsync("Refund a card payment in full");
        var story = await TodayStoryAsync("Refund search", TodayDaysAgo(3), full);
        var blocked = await TodayBlockedAsync(World.Project, "Blocked card", World.Member.Id, TodayDaysAgo(1));
        var credential = await TodayCredentialAsync(kind);

        var read = await TodayReadAsync(credential, World.Project);

        Assert.That(
            read.All().Select(item => (item.Kind, item.Owner, item.IssueKey)),
            Is.EqualTo(new[]
            {
                (TodayKind.ISSUE_BLOCKED, NeedsYouOwner.YOU, (string?)blocked),
                (TodayKind.CASES_TO_RUN, NeedsYouOwner.ANYONE, story),
            }));
    }

    [TestCase("ungranted"), TestCase("archived"), TestCase("foreign"), TestCase("unknown")]
    [Category("AC27")]
    public async Task Should_AnswerNotFound_When_TheNamedProjectIsNotOneTheCallerReads(string which)
    {
        var (caller, projectId) = await TodayUnreadableAsync(which);

        var response = await new TodayClient(Api, caller.Token).GetRawAsync(projectId.ToString("D"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Status, Is.EqualTo(404), response.Content);
    }

    [Test, Category("AC27")]
    public async Task Should_AnswerBadRequest_When_TheProjectIdIsNotAUuid()
    {
        var response = await new TodayClient(Api, World.Member.Token).GetRawAsync("payments", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Status, Is.EqualTo(400), response.Content);
    }

    [Test, Category("AC27")]
    public async Task Should_AnswerUnauthorized_When_NoCredentialIsSent()
    {
        var response = await new TodayClient(Api, string.Empty).GetRawAsync(null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
    }
}
