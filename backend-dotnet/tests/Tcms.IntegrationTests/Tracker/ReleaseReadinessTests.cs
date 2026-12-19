using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tracker.Releases;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// Whether a release is done and proven: the latest verdict of each linked case against this version, and counts that are absent
/// rather than zero when nothing has run. Ports the Java <c>tracker.release.ReleaseReadinessTest</c> (plan 030 Q2); like it, writes
/// <c>execution_fact</c> rows directly.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ReleaseReadinessTests : DotnetOnlyTest
{
    private Guid company;
    private ReleaseFlow releases = null!;
    private IssueRows issues = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "RDY", "Readiness Project", Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
        issues = new IssueRows(Seed, company, project, "RDY", Cancellation);
        releases = new ReleaseFlow(
            new TrackerServices(App, company), Seed, issues, company, project, manager, App.Time.GetUtcNow(), Cancellation);
    }

    [Test]
    public async Task Should_NameTheBlockingStory_When_ADoneStorysLinkedCaseFailed()
    {
        var release = await releases.ReleaseAsync("2.4", 17);
        var story = await releases.DoneStoryAsync(release, "Guest checkout without an account");
        var passing = await issues.CaseAsync("Guest order, valid card");
        var failing = await issues.CaseAsync("Guest order, expired card");
        await releases.VerifiedByAsync(story, passing.Id, failing.Id);
        await releases.ResultAsync(passing.Id, "2.4", "PASSED", 3);
        await releases.ResultAsync(failing.Id, "2.4", "FAILED", 2);

        var answer = await releases.ReadinessAsync(release);

        Assert.That(answer.Blockers.Select(blocker => blocker.Key), Is.EqualTo(new[] { story }));
        Assert.Multiple(() =>
        {
            Assert.That(answer.Verdict, Is.EqualTo(ReleaseVerdict.NOT_READY));
            Assert.That(answer.Stories.Done, Is.EqualTo(answer.Stories.Total));
            Assert.That(answer.Tests.Failed, Is.EqualTo(1));
            Assert.That(answer.Blockers.SelectMany(blocker => blocker.FailedCaseKeys), Is.EqualTo(new[] { failing.Key }));
            Assert.That(answer.Blockers.Select(blocker => blocker.CasesPassed), Is.EqualTo(new[] { 1 }));
        });
    }

    [Test]
    public async Task Should_SayNotTestedWithAbsentCounts_When_NothingHasRun()
    {
        var release = await releases.ReleaseAsync("2.5", 60);
        var story = await releases.DoneStoryAsync(release, "Search relevance");
        await releases.VerifiedByAsync(story, (await issues.CaseAsync("Relevance smoke")).Id);

        var answer = await releases.ReadinessAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Verdict, Is.EqualTo(ReleaseVerdict.NOT_TESTED));
            Assert.That(answer.Tests.HasRun, Is.False);
            Assert.That(answer.Tests.Failed, Is.Null, "a zero would read as a clean release");
            Assert.That(answer.Tests.Passed, Is.Null);
            Assert.That(answer.Tests.Untested, Is.Null);
            Assert.That(answer.Tests.LinkedCases, Is.EqualTo(1));
            Assert.That(answer.Blockers, Is.Empty);
        });
    }

    [Test]
    public async Task Should_SayNotReady_When_NothingHasRunAndAStoryIsOpen()
    {
        var release = await releases.ReleaseAsync("2.6");
        var open = await releases.TargetedStoryAsync(release, "Still in progress");

        var answer = await releases.ReadinessAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Verdict, Is.EqualTo(ReleaseVerdict.NOT_READY));
            Assert.That(answer.Tests.HasRun, Is.False);
            Assert.That(answer.Blockers.Select(blocker => blocker.Key), Is.EqualTo(new[] { open }));
        });
    }

    [Test]
    public async Task Should_SayReady_When_EveryStoryIsDoneAndEveryCasePasses()
    {
        var release = await releases.ReleaseAsync("2.3", -20);
        var story = await releases.DoneStoryAsync(release, "Accessibility pass");
        var passing = await issues.CaseAsync("Contrast on the checkout button");
        await releases.VerifiedByAsync(story, passing.Id);
        await releases.ResultAsync(passing.Id, "2.3", "PASSED", 1);

        var answer = await releases.ReadinessAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Verdict, Is.EqualTo(ReleaseVerdict.READY));
            Assert.That(answer.Tests.Passed, Is.EqualTo(1));
            Assert.That(answer.Tests.Untested, Is.Zero);
            Assert.That(answer.Blockers, Is.Empty);
        });
    }

    [Test]
    public async Task Should_TakeTheLatestResult_When_AFailureFollowsAPass()
    {
        var release = await releases.ReleaseAsync("2.7");
        var story = await releases.DoneStoryAsync(release, "Card capture without a redirect");
        var flaky = await issues.CaseAsync("Card capture without leaving the page");
        await releases.VerifiedByAsync(story, flaky.Id);
        await releases.ResultAsync(flaky.Id, "2.7", "PASSED", 2);
        await releases.ResultAsync(flaky.Id, "2.7", "FAILED", 1);

        var answer = await releases.ReadinessAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Verdict, Is.EqualTo(ReleaseVerdict.NOT_READY));
            Assert.That(answer.Tests.Failed, Is.EqualTo(1));
            Assert.That(answer.Tests.Passed, Is.Zero);
        });
    }

    [Test]
    public async Task Should_NotCountTheResult_When_ItWasRunAgainstAnotherVersion()
    {
        var release = await releases.ReleaseAsync("2.8");
        var story = await releases.DoneStoryAsync(release, "Gift cards");
        var linked = await issues.CaseAsync("Apply a gift card");
        await releases.VerifiedByAsync(story, linked.Id);
        await releases.ResultAsync(linked.Id, "2.7", "PASSED", 1);

        var answer = await releases.ReadinessAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Verdict, Is.EqualTo(ReleaseVerdict.NOT_TESTED));
            Assert.That(answer.Tests.HasRun, Is.False);
        });
    }

    [Test]
    public async Task Should_BlockNothing_When_TheOpenIssueIsASpike()
    {
        var release = await releases.ReleaseAsync("2.9");
        await releases.DoneStoryAsync(release, "A shippable story");
        var spike = await issues.AddAsync("Spike", "Can we drop the legacy cart cookie?", null);
        await Seed.TargetIssueRowAsync(company, spike, release, Cancellation);

        var answer = await releases.ReadinessAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Stories.Total, Is.EqualTo(1));
            Assert.That(answer.Stories.ExcludedSpikes, Is.EqualTo(1));
            Assert.That(answer.Verdict, Is.EqualTo(ReleaseVerdict.NOT_TESTED));
            Assert.That(answer.Blockers, Is.Empty);
        });
    }

    [Test]
    public async Task Should_OrderVersionsByKey_When_TheyAreListed()
    {
        await releases.ReleaseAsync("1.10");
        await releases.ReleaseAsync("4.3.0");
        await releases.ReleaseAsync("1.9");
        await releases.ReleaseAsync("4.3.0-rc.1");

        var listed = await releases.ListAsync();

        Assert.That(listed.Select(release => release.Version), Is.EqualTo(new[] { "1.9", "1.10", "4.3.0-rc.1", "4.3.0" }));
    }

    [Test]
    public async Task Should_NotRestampReleasedAt_When_PublishedTwice()
    {
        var release = await releases.ReleaseAsync("3.0");
        var first = await releases.PublishAsync(release);
        await Seed.BackdateReleasedAtAsync(company, release, Cancellation);

        var second = await releases.PublishAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(first.Status, Is.EqualTo(ReleaseStatus.RELEASED));
            Assert.That(second.ReleasedAt, Is.EqualTo(first.ReleasedAt?.AddDays(-1)), "the stored stamp, not a new one");
        });
    }

    [Test]
    public async Task Should_AnswerDuplicate_When_TheVersionIsTaken()
    {
        await releases.ReleaseAsync("2.4");

        var gate = await releases.CreateAsync("2.4");

        TrackerAnswers.Arm<ReleaseOutcome.Duplicate, ReleaseOutcome>(gate);
    }

    [Test]
    public async Task Should_NameTheCaseIds_When_ALinkedCaseIsNotTheProjects()
    {
        var story = await issues.StoryAsync("Something to prove");

        var gate = await releases.VerifyAsync(story, Ids.NewId());

        var refused = TrackerAnswers.Arm<VerificationOutcome.Invalid, VerificationOutcome>(gate);
        Assert.That(refused.Errors.Keys, Does.Contain("caseIds"));
    }

    [Test]
    public async Task Should_ListTheStoriesOfACase_When_TwoAreVerifiedByIt()
    {
        var first = await issues.StoryAsync("First story");
        var second = await issues.StoryAsync("Second story");
        var shared = await issues.CaseAsync("Cart survives sign-in mid-checkout");
        await releases.VerifiedByAsync(first, shared.Id);
        await releases.VerifiedByAsync(second, shared.Id);

        var found = await releases.VerificationsAsync();

        Assert.That(found.Select(entry => entry.CaseId), Is.EqualTo(new[] { shared.Id }));
        Assert.That(found.SelectMany(entry => entry.Issues).Select(issue => issue.Key), Is.EquivalentTo(new[] { first, second }));
    }
}
