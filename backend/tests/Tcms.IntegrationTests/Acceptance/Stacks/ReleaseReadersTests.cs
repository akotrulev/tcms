using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC18, AC19 and AC20 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c>: the counted set readiness and burn-up share,
/// results matched to a stack and a version, and the roadmap's lanes (TP-057, TP-059–TP-066, TP-068). Red until B4 on the old counted
/// set, the version-only result match and the old roadmap shape. Results arrive through the real ingestion endpoint and both fact
/// tables are filled before a reader is asked (<see cref="ReaderFactsFlow"/>). Where the spec is silent: a result naming a stack that does
/// not exist counts for no release and is not in <c>resultsWithoutStack</c> (OQ7), and the day a cut or close is drawn on is the UTC day
/// (OQ10).
/// </summary>
[TestFixture]
public sealed class ReleaseReadersTests : StacksTest
{
    private const string RefundKey = "com.acme.RefundTest#refundsInFull";

    private static readonly DateTimeOffset LastYear = new(2025, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private ReaderFactsFlow Facts => new(Suite.App);

    [Test, Category("AC18"), Category("TP-057")]
    public async Task Should_CountAStoryAndItsTaskOnce_When_ReadinessAndBurnUpReadTheRelease()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.1.0");
        var story = await Flow.TargetingStoryAsync("Checkout", backend);
        var ownTask = await Flow.IssueAsync("Sub-task", "Checkout task", story);
        await Flow.PlaceAsync(ownTask, backend.Stack, backend.Release, null);
        await Flow.IncludedStoryAsync("Refunds", backend);
        var elsewhere = await Flow.TargetingStoryAsync("Frontend story", frontend);
        var strayTask = await Flow.IssueAsync("Sub-task", "Task of a frontend story", elsewhere);
        await Flow.PlaceAsync(strayTask, backend.Stack, backend.Release, null);
        var epic = await Flow.IssueAsync("Epic", "A programme");
        await Flow.PlaceAsync(epic, backend.Stack, backend.Release, null);
        await Facts.DeliverAsync(World.Company, Cancellation);

        var readiness = await Api.Releases(World.Manager.Token).ReadinessAsync(backend.Release, Cancellation);
        var burnUp = await Api.Analytics(World.Manager.Token).BurnUpAsync(World.Project, backend.Release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(readiness.Stories.Total, Is.EqualTo(3), "the story, the included story, and the task whose story is elsewhere");
            Assert.That(readiness.Stories.Done, Is.EqualTo(1), "only the included one is done");
            Assert.That(burnUp.CountedTotal, Is.EqualTo(readiness.Stories.Total), "one predicate, two readers");
            Assert.That(burnUp.DoneTotal, Is.EqualTo(readiness.Stories.Done));
        });
    }

    [Test, Category("AC18"), Category("TP-059")]
    public async Task Should_RaiseAndLowerTheDoneLine_When_AnIssueIsMovedInAndOut()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Moves in and out", backend);
        var issues = Api.Issues(World.Member.Token);
        var analytics = Api.Analytics(World.Manager.Token);
        await Facts.DeliverAsync(World.Company, Cancellation);
        var targeting = await analytics.BurnUpAsync(World.Project, backend.Release, Cancellation);

        await issues.IncludeAsync(key, Cancellation);
        await Facts.DeliverAsync(World.Company, Cancellation);
        var included = await analytics.BurnUpAsync(World.Project, backend.Release, Cancellation);

        await issues.ExcludeAsync(key, Cancellation);
        await Facts.DeliverAsync(World.Company, Cancellation);
        var excluded = await analytics.BurnUpAsync(World.Project, backend.Release, Cancellation);

        var fact = await StackRows.FactPlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That((targeting.CountedTotal, targeting.DoneTotal), Is.EqualTo((1, 0)));
            Assert.That((included.CountedTotal, included.DoneTotal), Is.EqualTo((1, 1)));
            Assert.That((excluded.CountedTotal, excluded.DoneTotal), Is.EqualTo((1, 0)));
            Assert.That(fact.StackId, Is.EqualTo(backend.Stack), "the projection writes stack_id");
            Assert.That(fact.ReleaseId, Is.EqualTo(backend.Release));
            Assert.That(fact.AssignedAt, Is.Not.Null);
            Assert.That(fact.IncludedAt, Is.Null, "excluded again");
        });
    }

    [Test, Category("AC18"), Category("TP-060")]
    public async Task Should_SayNotReadyUntilEveryCountedIssueIsInAndItsCasesPass_When_ReadinessIsRead()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Pay by card", backend);
        var testCase = await Flow.CaseAsync("Refund the whole captured amount", RefundKey);
        await Seed.IssueCaseLinkRowAsync(World.Company, key, testCase, Cancellation);
        await Seed.ReleaseResultRowAsync(World.Company, World.Project, testCase, "2.4.0", "PASSED", true, TargetNow.AddHours(-1), Cancellation);
        await Facts.DeliverAsync(World.Company, Cancellation);
        var releases = Api.Releases(World.Manager.Token);

        var targeting = await releases.ReadinessAsync(backend.Release, Cancellation);
        await Api.Issues(World.Member.Token).IncludeAsync(key, Cancellation);
        await Facts.DeliverAsync(World.Company, Cancellation);
        var included = await releases.ReadinessAsync(backend.Release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(targeting.Verdict, Is.EqualTo(ReleaseVerdict.NOT_READY));
            Assert.That(targeting.Stories.Total, Is.EqualTo(1), "a targeting issue is in scope");
            Assert.That(targeting.Stories.Done, Is.Zero, "and not done");
            Assert.That(included.Verdict, Is.EqualTo(ReleaseVerdict.READY));
            Assert.That(included.Stories.Done, Is.EqualTo(1));
        });
    }

    [Test, Category("AC19"), Category("TP-061")]
    public async Task Should_CountResultsForTheNamedStackOnly_When_TheStackAndVersionAreGiven()
    {
        var (backend, frontend) = await TwoStacksSharing240Async();

        await PostAsync("ci-1", "2.4.0", "Backend");
        await Facts.DeliverAsync(World.Company, Cancellation);

        var backendReadiness = await Api.Releases(World.Manager.Token).ReadinessAsync(backend.Release, Cancellation);
        var frontendReadiness = await Api.Releases(World.Manager.Token).ReadinessAsync(frontend.Release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(backendReadiness.Tests.HasRun, Is.True);
            Assert.That(backendReadiness.Tests.Passed, Is.EqualTo(1));
            Assert.That(frontendReadiness.Tests.HasRun, Is.False, "the same version of another stack is not this release");
        });
    }

    [Test, Category("AC19"), Category("TP-061")]
    public async Task Should_MatchTheStackNameInAnyCase_When_ResultsNameBackendInLowercase()
    {
        var (backend, frontend) = await TwoStacksSharing240Async();

        await PostAsync("ci-1", "2.4.0", "backend");
        await Facts.DeliverAsync(World.Company, Cancellation);

        var backendReadiness = await Api.Releases(World.Manager.Token).ReadinessAsync(backend.Release, Cancellation);
        var frontendReadiness = await Api.Releases(World.Manager.Token).ReadinessAsync(frontend.Release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(backendReadiness.Tests.Passed, Is.EqualTo(1));
            Assert.That(frontendReadiness.Tests.HasRun, Is.False);
        });
    }

    [Test, Category("AC19"), Category("TP-062")]
    public async Task Should_CountForTheOneStackHoldingTheVersion_When_ResultsNameOnlyAVersion()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.1.0");
        var testCase = await Flow.CaseAsync("Refund the whole captured amount", RefundKey);
        await LinkStoryAsync(backend, "Backend story", testCase);
        await LinkStoryAsync(frontend, "Frontend story", testCase);

        await PostAsync("ci-1", "2.4.0", null);
        await Facts.DeliverAsync(World.Company, Cancellation);

        var backendReadiness = await Api.Releases(World.Manager.Token).ReadinessAsync(backend.Release, Cancellation);
        var frontendReadiness = await Api.Releases(World.Manager.Token).ReadinessAsync(frontend.Release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(backendReadiness.Tests.Passed, Is.EqualTo(1));
            Assert.That(backendReadiness.Tests.ResultsWithoutStack, Is.Zero);
            Assert.That(frontendReadiness.Tests.HasRun, Is.False);
        });
    }

    [Test, Category("AC19"), Category("TP-062")]
    public async Task Should_CountForNeitherAndReportThem_When_TwoStacksHoldTheVersionAndResultsNameNoStack()
    {
        var (backend, frontend) = await TwoStacksSharing240Async();

        await PostAsync("ci-1", "2.4.0", null);
        await Facts.DeliverAsync(World.Company, Cancellation);

        var releases = Api.Releases(World.Manager.Token);
        var backendReadiness = await releases.ReadinessAsync(backend.Release, Cancellation);
        var frontendReadiness = await releases.ReadinessAsync(frontend.Release, Cancellation);
        var listed = await releases.ListAsync(World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(backendReadiness.Tests.HasRun, Is.False);
            Assert.That(frontendReadiness.Tests.HasRun, Is.False);
            Assert.That(backendReadiness.Tests.ResultsWithoutStack, Is.EqualTo(1));
            Assert.That(frontendReadiness.Tests.ResultsWithoutStack, Is.EqualTo(1));
            Assert.That(listed.Single(release => release.Id == backend.Release).Readiness.ResultsWithoutStack, Is.EqualTo(1));
            Assert.That(listed.Single(release => release.Id == frontend.Release).Readiness.ResultsWithoutStack, Is.EqualTo(1));
        });
    }

    [Test, Category("AC19"), Category("TP-062")]
    public async Task Should_MatchNoRelease_When_NoStackHoldsTheVersionNamed()
    {
        var (backend, frontend) = await TwoStacksSharing240Async();

        await PostAsync("ci-1", "9.9.9", null);
        await Facts.DeliverAsync(World.Company, Cancellation);

        var releases = Api.Releases(World.Manager.Token);
        var backendReadiness = await releases.ReadinessAsync(backend.Release, Cancellation);
        var frontendReadiness = await releases.ReadinessAsync(frontend.Release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(backendReadiness.Tests.HasRun, Is.False);
            Assert.That(frontendReadiness.Tests.HasRun, Is.False);
            Assert.That(backendReadiness.Tests.ResultsWithoutStack, Is.Zero);
            Assert.That(frontendReadiness.Tests.ResultsWithoutStack, Is.Zero);
        });
    }

    [Test, Category("AC19"), Category("AC13"), Category("TP-063")]
    public async Task Should_CountForNoReleaseAndNotAsWithoutStack_When_ResultsNameAStackThatDoesNotExist()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var testCase = await Flow.CaseAsync("Refund the whole captured amount", RefundKey);
        await LinkStoryAsync(backend, "Backend story", testCase);

        await PostAsync("ci-1", "2.4.0", "Backed");
        await Facts.DeliverAsync(World.Company, Cancellation);

        var readiness = await Api.Releases(World.Manager.Token).ReadinessAsync(backend.Release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(readiness.Tests.HasRun, Is.False, "a rename that CI has not followed stops matching");
            Assert.That(readiness.Tests.ResultsWithoutStack, Is.Zero, "OQ7: results naming a stack are not 'without a stack'");
        });
    }

    [Test, Category("AC19"), Category("TP-064")]
    public async Task Should_KeepTheStackAsTextOnARunMadeByHand_When_TheBodyNamesOne()
    {
        var testCase = await Flow.CaseAsync("Refund the whole captured amount", RefundKey);
        var runs = Api.Runs(World.Manager.Token);

        var made = await runs.CreateAsync(
            World.Project,
            RunBodies.OnCases("Regression 2.4.0", testCase).With("releaseVersion", "2.4.0").With("releaseStack", "Backend"),
            null,
            HttpStatusCode.Created,
            Cancellation);
        var cloned = await runs.CloneAsync(World.Project, made.Id, RunBodies.Named("Regression again"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(made.ReleaseStack, Is.EqualTo("Backend"));
            Assert.That(made.ReleaseVersion, Is.EqualTo("2.4.0"));
            Assert.That(cloned.ReleaseStack, Is.Null, "a clone takes no stack: the run-clone input does not carry one");
        });
    }

    [Test, Category("AC20"), Category("TP-065")]
    public async Task Should_DrawOneLanePerActiveStackInOrderWithOpenReleasesAtTheirDates_When_TheRoadmapIsRead()
    {
        await Flow.StackAsync("Backend", "2.5.0", new DateOnly(2027, 3, 1));
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        await Seed.ClosedReleaseRowAsync(World.Company, World.Project, legacy, "0.9.0", LastYear, LastYear.AddDays(2), Cancellation);

        var roadmap = await Api.Releases(World.Member.Token).RoadmapAsync(World.Project, Cancellation);

        var backendLane = roadmap.Lanes.Single(lane => lane.Stack.Name == "Backend");
        var mainLane = roadmap.Lanes.Single(lane => lane.Stack.Name == "Main");
        Assert.Multiple(() =>
        {
            Assert.That(roadmap.Lanes.Select(lane => lane.Stack.Name), Is.EqualTo(new[] { "Main", "Backend" }), "none for the archived stack");
            Assert.That(backendLane.Releases.Select(release => release.Version), Is.EqualTo(new[] { "2.5.0" }));
            Assert.That(backendLane.Releases.Single().Date?.Date, Is.EqualTo(new DateTime(2027, 3, 1)));
            Assert.That(mainLane.Releases.Select(release => release.Version), Is.EqualTo(new[] { "1.0.0" }), "no date, still in its lane");
            Assert.That(mainLane.Releases.Single().Date, Is.Null);
        });
    }

    [Test, Category("AC20"), Category("TP-066")]
    public async Task Should_ListAnEpicOnTheReleaseOfAnyDescendant_When_AChildOrGrandchildTargetsIt()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0", new DateOnly(2027, 3, 1));
        var viaChild = await Flow.IssueAsync("Epic", "Reached by a child");
        var child = await Flow.IssueAsync("Story", "The child", viaChild);
        await Flow.PlaceAsync(child, backend.Stack, backend.Release, null);
        var viaGrandchild = await Flow.IssueAsync("Epic", "Reached by a grandchild");
        var story = await Flow.IssueAsync("Story", "Untagged story", viaGrandchild);
        var grandchild = await Flow.IssueAsync("Sub-task", "The grandchild", story);
        await Flow.PlaceAsync(grandchild, backend.Stack, backend.Release, null);
        var empty = await Flow.IssueAsync("Epic", "Nothing under it");

        var roadmap = await Api.Releases(World.Member.Token).RoadmapAsync(World.Project, Cancellation);

        var release = roadmap.Lanes.Single(lane => lane.Stack.Name == "Backend").Releases.Single();
        Assert.Multiple(() =>
        {
            Assert.That(release.Epics.Select(epic => epic.Key), Is.EquivalentTo(new[] { viaChild, viaGrandchild }));
            Assert.That(roadmap.Unscheduled.Select(epic => epic.Key), Is.EqualTo(new[] { empty }));
        });
    }

    [Test, Category("AC20"), Category("TP-066")]
    public async Task Should_DrawACutReleaseAtItsCutTimeAndAClosedOneAtItsClosedTime_When_TheRoadmapIsRead()
    {
        var backend = await Flow.StackAsync("Backend", "2.6.0");
        await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.5.0", new DateTimeOffset(2027, 6, 15, 10, 0, 0, TimeSpan.Zero), Cancellation);
        await Seed.ClosedReleaseRowAsync(
            World.Company,
            World.Project,
            backend.Stack,
            "2.4.0",
            new DateTimeOffset(2027, 4, 20, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 5, 1, 10, 0, 0, TimeSpan.Zero),
            Cancellation);

        var roadmap = await Api.Releases(World.Member.Token).RoadmapAsync(World.Project, Cancellation);

        var releases = roadmap.Lanes.Single(lane => lane.Stack.Name == "Backend").Releases;
        Assert.Multiple(() =>
        {
            Assert.That(releases.Single(release => release.Version == "2.5.0").Date?.Date, Is.EqualTo(new DateTime(2027, 6, 15)));
            Assert.That(releases.Single(release => release.Version == "2.4.0").Date?.Date, Is.EqualTo(new DateTime(2027, 5, 1)));
        });
    }

    [Test, Category("AC20"), Category("TP-068")]
    public async Task Should_DrawTheReleaseOnTheUtcDay_When_ItWasCutAt2330OnThe31stOfDecember()
    {
        var backend = await Flow.StackAsync("Backend", "2.6.0");
        await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.5.0", new DateTimeOffset(2027, 12, 31, 23, 30, 0, TimeSpan.Zero), Cancellation);

        var roadmap = await Api.Releases(World.Member.Token).RoadmapAsync(World.Project, Cancellation);

        var cut = roadmap.Lanes.Single(lane => lane.Stack.Name == "Backend").Releases.Single(release => release.Version == "2.5.0");
        Assert.That(cut.Date?.Date, Is.EqualTo(new DateTime(2027, 12, 31)), "OQ10: the UTC day");
    }

    private async Task<(StackIds Backend, StackIds Frontend)> TwoStacksSharing240Async()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "2.4.0");
        var testCase = await Flow.CaseAsync("Refund the whole captured amount", RefundKey);
        await LinkStoryAsync(backend, "Backend story", testCase);
        await LinkStoryAsync(frontend, "Frontend story", testCase);
        return (backend, frontend);
    }

    private async Task LinkStoryAsync(StackIds stack, string title, Guid testCase)
    {
        var key = await Flow.TargetingStoryAsync(title, stack);
        await Seed.IssueCaseLinkRowAsync(World.Company, key, testCase, Cancellation);
    }

    private async Task PostAsync(string idempotencyKey, string version, string? stack)
    {
        var report = JUnitReportBuilder.Report(JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull"));
        var body = IngestionBodies.Junit(report).With("releaseVersion", version).With("releaseStack", stack);
        await Api.Ingestions(World.Ci.Token).IngestAsync(World.Project, body, idempotencyKey, HttpStatusCode.Created, Cancellation);
    }
}
