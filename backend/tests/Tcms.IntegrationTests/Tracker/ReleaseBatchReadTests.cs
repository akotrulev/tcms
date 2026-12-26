using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The release list and the roadmap read all their releases at once: the same number of queries for two releases as for six,
/// and for each release the figures its own detail and readiness answer. The releases are on three stacks besides the seeded
/// <c>Main</c>, and share cases and version texts, so a read that mixed two releases up would show.
/// </summary>
[TestFixture]
public sealed class ReleaseBatchReadTests : ApiTest
{
    private static readonly DateTimeOffset LastYear = new(2025, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private Guid company;
    private Guid project;
    private Guid managerId;
    private string manager = string.Empty;
    private IssueRows issues = null!;
    private Guid backend;
    private string epic = string.Empty;
    private SeededCase passing = null!;
    private SeededCase failing = null!;
    private SeededCase shared = null!;
    private string shippedStory = string.Empty;

    private ReleaseClient Releases => Api.Releases(manager);

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "BAT", "Batched Releases Project", Cancellation);
        managerId = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [project], Cancellation);
        manager = await IssuedSessionAsync(managerId, company);
        issues = new IssueRows(Seed, company, project, "BAT", Cancellation);
    }

    [Test]
    public async Task Should_RunAsManyQueriesForSixReleasesAsForTwo_When_TheListIsRead()
    {
        using var counter = new StatementCounter(Api.TraceId);
        await SeedTheCutReleaseAsync();
        await Releases.ListAsync(project, Cancellation);
        counter.Reset();
        var two = await Releases.ListAsync(project, Cancellation);
        var forTwo = counter.Queries.Count;

        await SeedFourMoreReleasesAsync();
        counter.Reset();
        var six = await Releases.ListAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That((two.Count, six.Count), Is.EqualTo((2, 6)), "releases listed");
            Assert.That(counter.Queries, Has.Count.EqualTo(forTwo), "queries for six releases, against those for two");
        });
    }

    [Test]
    public async Task Should_RunAsManyQueriesForSixReleasesAsForTwo_When_TheRoadmapIsRead()
    {
        using var counter = new StatementCounter(Api.TraceId);
        await SeedTheCutReleaseAsync();
        await Releases.RoadmapAsync(project, Cancellation);
        counter.Reset();
        var two = await Releases.RoadmapAsync(project, Cancellation);
        var forTwo = counter.Queries.Count;

        await SeedFourMoreReleasesAsync();
        counter.Reset();
        var six = await Releases.RoadmapAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                (two.Lanes.Sum(lane => lane.Releases.Count), six.Lanes.Sum(lane => lane.Releases.Count)),
                Is.EqualTo((2, 6)),
                "releases drawn");
            Assert.That(counter.Queries, Has.Count.EqualTo(forTwo), "queries for six releases, against those for two");
        });
    }

    [Test]
    public async Task Should_ReadNothingOfAnyRelease_When_TheListIsEmpty()
    {
        await SeedTheCutReleaseAsync();
        using var counter = new StatementCounter(Api.TraceId);

        var closed = await Releases.ListAsync(project, Cancellation, ("status", "CLOSED"));

        Assert.That(closed, Is.Empty);
        Assert.That(
            counter.Queries,
            Has.None.Contains("execution_fact").Or.Contains("issue_link").Or.Contains("release_check").Or.Contains("issue_status"));
    }

    [Test]
    public async Task Should_AnswerEachReleasesOwnFigures_When_ReleasesShareVersionTextsAndCases()
    {
        await SeedTheCutReleaseAsync();
        await SeedFourMoreReleasesAsync();

        var listed = await Releases.ListAsync(project, Cancellation);

        Assert.That(
            listed.Select(Figures),
            Is.EquivalentTo(new[]
            {
                "Main 1.0.0 OPEN targeting=0 included=0 NOT_TESTED stories=0/0 cases=0 passed=- failed=- withoutStack=0 testing=-",
                "Backend v3.1 CUT targeting=1 included=2 NOT_READY stories=2/3 cases=3 passed=1 failed=1 withoutStack=1 "
                + $"testing=toTest:0,passed:1,failed:1,retest:0,notTested:0,blocking:{shippedStory}",
                "Backend 2.0 CLOSED targeting=0 included=1 READY stories=1/1 cases=1 passed=1 failed=0 withoutStack=0 "
                + "testing=toTest:0,passed:0,failed:0,retest:0,notTested:1,blocking:",
                "Backend 3.2 OPEN targeting=1 included=0 NOT_READY stories=0/1 cases=1 passed=- failed=- withoutStack=0 testing=-",
                "Frontend v3.1 CLOSED targeting=0 included=1 NOT_READY stories=1/1 cases=1 passed=0 failed=1 withoutStack=1 "
                + "testing=toTest:1,passed:0,failed:0,retest:0,notTested:0,blocking:",
                "Mobile V3.1 OPEN targeting=1 included=0 NOT_READY stories=0/1 cases=1 passed=1 failed=0 withoutStack=0 testing=-",
            }));
    }

    [Test]
    public async Task Should_AnswerWhatEachReleasesDetailAndReadinessAnswer_When_TheListAndRoadmapAreRead()
    {
        await SeedTheCutReleaseAsync();
        await SeedFourMoreReleasesAsync();

        var listed = await Releases.ListAsync(project, Cancellation);
        var drawn = (await Releases.RoadmapAsync(project, Cancellation)).Lanes.SelectMany(lane => lane.Releases).ToList();
        var alone = new List<string>();
        foreach (var summary in listed)
        {
            var detail = await Releases.GetAsync(summary.Id, Cancellation);
            var readiness = await Releases.ReadinessAsync(summary.Id, Cancellation);
            alone.Add(Figures(
                summary.Id,
                detail.StackName,
                detail.Version,
                detail.Status,
                (detail.TargetingCount, detail.IncludedCount),
                (readiness.Verdict, readiness.Stories.Done, readiness.Stories.Total),
                (readiness.Tests.LinkedCases, readiness.Tests.Passed, readiness.Tests.Failed, readiness.Tests.ResultsWithoutStack),
                detail.Testing));
        }

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(summary => $"{summary.Id} {Figures(summary)}"), Is.EqualTo(alone.ToArray()), "the list");
            Assert.That(
                drawn.Select(release => (release.Id, release.Verdict)),
                Is.EquivalentTo(listed.Select(summary => (summary.Id, summary.Readiness.Verdict))),
                "the roadmap's verdicts");
        });
    }

    private static string Figures(ReleaseSummary summary) => Describe(
        summary.StackName,
        summary.Version,
        summary.Status,
        (summary.TargetingCount, summary.IncludedCount),
        (summary.Readiness.Verdict, summary.Readiness.StoriesDone, summary.Readiness.StoriesTotal),
        (summary.Readiness.LinkedCases, summary.Readiness.CasesPassed, summary.Readiness.CasesFailed,
            summary.Readiness.ResultsWithoutStack),
        summary.Testing);

    private static string Figures(
        Guid id,
        string stack,
        string version,
        ReleaseStatus status,
        (int Targeting, int Included) counts,
        (ReleaseVerdict Verdict, int Done, int Total) stories,
        (int Linked, int? Passed, int? Failed, int WithoutStack) tests,
        ReleaseTesting? testing) =>
        $"{id} {Describe(stack, version, status, counts, stories, tests, testing)}";

    private static string Describe(
        string stack,
        string version,
        ReleaseStatus status,
        (int Targeting, int Included) counts,
        (ReleaseVerdict Verdict, int Done, int Total) stories,
        (int Linked, int? Passed, int? Failed, int WithoutStack) tests,
        ReleaseTesting? testing)
    {
        var tested = testing is null
            ? "-"
            : $"toTest:{testing.ToTest},passed:{testing.Passed},failed:{testing.Failed},retest:{testing.Retest},"
                + $"notTested:{testing.NotTested},blocking:{string.Join('+', testing.MustTestBlocking)}";
        return $"{stack} {version} {status} targeting={counts.Targeting} included={counts.Included} {stories.Verdict} "
            + $"stories={stories.Done}/{stories.Total} cases={tests.Linked} passed={tests.Passed?.ToString() ?? "-"} "
            + $"failed={tests.Failed?.ToString() ?? "-"} withoutStack={tests.WithoutStack} testing={tested}";
    }

    /// <summary>
    /// <c>Backend v3.1</c>, cut: two stories in it and one only targeting, under an epic, with a task under the first; linked
    /// cases that passed, failed, never ran for this stack and were deleted; and two verdicts on one issue.
    /// </summary>
    private async Task SeedTheCutReleaseAsync()
    {
        backend = await Seed.StackRowAsync(company, project, "Backend", 2, null, Cancellation);
        var release = await Seed.CutReleaseRowAsync(company, project, backend, "v3.1", LastYear, Cancellation);
        epic = await issues.EpicAsync("Checkout");

        shippedStory = await PutInAsync(release, "Guest checkout", epic);
        var task = await issues.SubTaskAsync("Wire the guest form", shippedStory);
        await Seed.PlaceIssueRowAsync(company, task, backend, release, LastYear, Cancellation);
        await Seed.MustTestIssueRowAsync(company, task, Cancellation);
        var second = await PutInAsync(release, "Saved cards", epic);
        var targeted = await TargetAsync(release, "Gift cards", epic);

        passing = await issues.CaseAsync("Guest order, valid card");
        failing = await issues.CaseAsync("Guest order, expired card");
        shared = await issues.CaseAsync("Apply a gift card");
        var deleted = await issues.CaseAsync("Retired path");
        await issues.LinkAsync(shippedStory, passing.Id);
        await issues.LinkAsync(shippedStory, failing.Id);
        await issues.LinkAsync(shippedStory, deleted.Id);
        await issues.LinkAsync(second, passing.Id);
        await issues.LinkAsync(targeted, shared.Id);

        await InRunAsync(passing, "v3.1", "BACKEND", "PASSED", 5);
        await InRunAsync(failing, "v3.1", "Backend", "PASSED", 4);
        await InRunAsync(failing, "v3.1", "Backend", "FAILED", 3);
        await InRunAsync(deleted, "v3.1", "Backend", "FAILED", 3);
        await Seed.SoftDeleteCaseAsync(company, deleted.Id, Cancellation);

        await Seed.VerdictRowAsync(company, release, shippedStory, "FAIL", managerId, Cancellation);
        await Seed.VerdictRowAsync(company, release, second, "FAIL", managerId, Cancellation);
        await Seed.VerdictRowAsync(company, release, second, "PASS", managerId, Cancellation);
    }

    /// <summary>
    /// <c>Backend 2.0</c> closed and <c>3.2</c> open, <c>Frontend v3.1</c> closed, which shares its version text with the cut
    /// release, and <c>Mobile V3.1</c> open, which differs from both only in case.
    /// </summary>
    private async Task SeedFourMoreReleasesAsync()
    {
        var frontend = await Seed.StackRowAsync(company, project, "Frontend", 3, null, Cancellation);
        var mobile = await Seed.StackRowAsync(company, project, "Mobile", 4, null, Cancellation);
        var earlier = await Seed.ClosedReleaseRowAsync(company, project, backend, "2.0", LastYear, LastYear.AddDays(2), Cancellation);
        var next = await Seed.OpenReleaseRowAsync(company, project, backend, "3.2", null, Cancellation);
        var web = await Seed.ClosedReleaseRowAsync(company, project, frontend, "v3.1", LastYear, LastYear.AddDays(3), Cancellation);
        var app = await Seed.OpenReleaseRowAsync(company, project, mobile, "V3.1", null, Cancellation);

        var old = await PutInAsync(earlier, "One-page checkout", null);
        await issues.LinkAsync(old, passing.Id);
        await ResultAsync(passing, "2.0", "PASSED", 9);
        await Seed.VerdictRowAsync(company, earlier, old, "NOT_TESTED", managerId, Cancellation);

        await Seed.VerdictRowAsync(company, earlier, shippedStory, "PASS", managerId, Cancellation);

        var coming = await TargetAsync(next, "Wallet payments", epic);
        await issues.LinkAsync(coming, (await issues.CaseAsync("Pay from a wallet")).Id);

        var page = await PutInAsync(web, "Gift card field", null);
        await issues.LinkAsync(page, shared.Id);
        await InRunAsync(shared, "v3.1", "frontend", "FAILED", 2);

        await ResultAsync(shared, "v3.1", "PASSED", 1);

        var screen = await TargetAsync(app, "Scan a gift card", null);
        await issues.LinkAsync(screen, shared.Id);
        await ResultAsync(shared, "V3.1", "PASSED", 1);
    }

    private async Task<string> TargetAsync(Guid releaseId, string title, string? epicKey)
    {
        var key = await issues.StoryAsync(title, epicKey);
        await Seed.TargetIssueRowAsync(company, key, releaseId, Cancellation);
        return key;
    }

    /// <summary>A done story in the release.</summary>
    private async Task<string> PutInAsync(Guid releaseId, string title, string? epicKey)
    {
        var key = await TargetAsync(releaseId, title, epicKey);
        await issues.DoneAsync(key);
        await Seed.IncludeIssueRowAsync(company, key, Cancellation);
        return key;
    }

    private Task ResultAsync(SeededCase seeded, string version, string statusKind, int hoursAgo) =>
        Seed.ReleaseResultRowAsync(
            company, project, seeded.Id, version, statusKind, statusKind == "PASSED", TargetNow.AddHours(-hoursAgo), Cancellation);

    private Task InRunAsync(SeededCase seeded, string version, string stack, string statusKind, int hoursAgo) =>
        Seed.StackResultRowAsync(
            company, project, seeded.Id, version, stack, statusKind, TargetNow.AddHours(-hoursAgo), Cancellation);
}
