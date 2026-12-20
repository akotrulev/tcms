using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC9 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c>: an issue targets its stack's open release and its work is
/// then moved in and out (TP-007, TP-050–TP-052). The two include operations answer <c>501 not-implemented</c> until B3, and the target
/// arm of a PATCH answers a missing refusal or a missing release until then. Where the spec is silent (OQ8) the contract's
/// operation text is the answer: a second include answers <c>200</c> unchanged, an exclude of a targeting issue answers <c>200</c>.
/// </summary>
[TestFixture]
public sealed class TargetAndIncludeTests : StacksTest
{
    private const string Unknown = "11111111-1111-4111-8111-111111111111";

    private static readonly DateTimeOffset LastYear = new(2025, 6, 1, 9, 0, 0, TimeSpan.Zero);

    [Test, Category("AC9"), Category("AC1"), Category("AC6"), Category("AC18"), Category("TP-007")]
    public async Task Should_ShowTheIssueInReleaseListReadinessAndBurnUp_When_ThePlanIsRunEndToEnd()
    {
        var backend = await ManagerStacks.CreateAsync(
            World.Project, new CaseBody().With("name", "Backend").With("firstVersion", "2.4.0"), null, HttpStatusCode.Created, Cancellation);
        var release = backend.OpenRelease!.Id;
        var issues = Api.Issues(World.Member.Token);
        var key = (await issues.CreateAsync(
            (await Flow.BodyAsync("Story", "Pay by card")).With("stackId", backend.Id).With("release", "TARGET"), Cancellation)).Key;
        await new ReaderFactsFlow(Suite.App).DeliverAsync(World.Company, Cancellation);
        var targeting = await Api.Releases(World.Manager.Token).GetAsync(release, Cancellation);
        var targetingBurnUp = await Api.Analytics(World.Manager.Token).BurnUpAsync(World.Project, release, Cancellation);

        await issues.IncludeAsync(key, Cancellation);
        await new ReaderFactsFlow(Suite.App).DeliverAsync(World.Company, Cancellation);

        var included = await Api.Releases(World.Manager.Token).GetAsync(release, Cancellation);
        var readiness = await Api.Releases(World.Manager.Token).ReadinessAsync(release, Cancellation);
        var burnUp = await Api.Analytics(World.Manager.Token).BurnUpAsync(World.Project, release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That((targeting.TargetingCount, targeting.IncludedCount), Is.EqualTo((1, 0)));
            Assert.That((targetingBurnUp.CountedTotal, targetingBurnUp.DoneTotal), Is.EqualTo((1, 0)));
            Assert.That((included.TargetingCount, included.IncludedCount), Is.EqualTo((0, 1)));
            Assert.That((readiness.Stories.Total, readiness.Stories.Done), Is.EqualTo((1, 1)));
            Assert.That((burnUp.CountedTotal, burnUp.DoneTotal), Is.EqualTo((1, 1)));
        });
    }

    [Test, Category("AC9"), Category("TP-050")]
    public async Task Should_ShowTargetingThenInThenTargeting_When_TheIssueIsTargetedMovedInAndOut()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TaggedStoryAsync("Pay by card", backend.Stack);
        var issues = Api.Issues(World.Member.Token);
        var releases = Api.Releases(World.Member.Token);

        var targeted = await issues.UpdateAsync(key, new CaseBody().With("release", "TARGET"), Cancellation);
        var whileTargeting = await releases.GetAsync(backend.Release, Cancellation);
        var listedTargeting = await issues.ListAsync(World.Project, Cancellation, ("releaseId", backend.Release.ToString("D")));
        var included = await issues.IncludeAsync(key, Cancellation);
        var whileIn = await releases.GetAsync(backend.Release, Cancellation);
        var excluded = await issues.ExcludeAsync(key, Cancellation);
        var afterExclude = await releases.GetAsync(backend.Release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(targeted.ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING));
            Assert.That(targeted.Release?.Id, Is.EqualTo(backend.Release));
            Assert.That((whileTargeting.TargetingCount, whileTargeting.IncludedCount), Is.EqualTo((1, 0)));
            Assert.That(listedTargeting.Select(row => row.Key), Is.EqualTo(new[] { key }), "listed under the release by releaseId");
            Assert.That(included.ReleaseState, Is.EqualTo(IssueReleaseState.IN));
            Assert.That((whileIn.TargetingCount, whileIn.IncludedCount), Is.EqualTo((0, 1)));
            Assert.That(excluded.ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING));
            Assert.That(excluded.Release?.Id, Is.EqualTo(backend.Release), "exclude keeps the target");
            Assert.That((afterExclude.TargetingCount, afterExclude.IncludedCount), Is.EqualTo((1, 0)));
        });
    }

    [Test, Category("AC9"), Category("TP-051")]
    public async Task Should_TargetFirstThenSetIn_When_AnIssueWithAStackButNoReleaseIsIncluded()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TaggedStoryAsync("Lands directly", backend.Stack);

        var included = await Api.Issues(World.Member.Token).IncludeAsync(key, Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(included.Release?.Id, Is.EqualTo(backend.Release));
            Assert.That(included.ReleaseState, Is.EqualTo(IssueReleaseState.IN));
            Assert.That(placement.IncludedAt, Is.Not.Null);
        });
    }

    [Test, Category("AC9"), Category("TP-051")]
    public async Task Should_AnswerUnchangedAndKeepTheStamp_When_AnIncludedIssueIsIncludedAgain()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.IncludedStoryAsync("Already in", backend);
        var before = await StackRows.PlacementAsync(World.Company, key, Cancellation);

        var again = await Api.Issues(World.Member.Token).IncludeAsync(key, Cancellation);

        var after = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(again.ReleaseState, Is.EqualTo(IssueReleaseState.IN));
            Assert.That(after.IncludedAt, Is.EqualTo(before.IncludedAt), "a second include does not restamp");
        });
    }

    [Test, Category("AC9"), Category("TP-051")]
    public async Task Should_AnswerUnchanged_When_ATargetingIssueIsExcluded()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Never in", backend);

        var excluded = await Api.Issues(World.Member.Token).ExcludeAsync(key, Cancellation);

        Assert.That(excluded.ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING));
    }

    [TestCase("Member")]
    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC9"), Category("AC7"), Category("TP-052")]
    public async Task Should_MoveTheIssueInAndOut_When_TheCallerHoldsIssueWrite(string actor)
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Moved by a credential", backend);
        var issues = Api.Issues(Actor(actor).Token);

        var included = await issues.IncludeRawAsync(key, Cancellation);
        var excluded = await issues.ExcludeRawAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(included.StatusCode, Is.EqualTo(HttpStatusCode.OK), included.Content);
            Assert.That(excluded.StatusCode, Is.EqualTo(HttpStatusCode.OK), excluded.Content);
        });
    }

    [TestCase(Method.Post, "/api/v1/issues/STK-1/release/include")]
    [TestCase(Method.Post, "/api/v1/issues/STK-1/release/exclude")]
    [Category("AC9"), Category("TP-052")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(method, path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test, Category("AC9"), Category("AC24"), Category("TP-052")]
    public async Task Should_Answer404_When_TheCallerHoldsNoGrantOnTheIssuesProject()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Not yours to move", backend);
        var stranger = Api.Issues(World.NoGrant.Token);

        var included = await stranger.IncludeRawAsync(key, Cancellation);
        var excluded = await stranger.ExcludeRawAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(included.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), included.Content);
            Assert.That(excluded.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), excluded.Content);
        });
    }

    [Test, Category("AC9"), Category("AC24"), Category("TP-052")]
    public async Task Should_Answer404_When_TheIssueBelongsToAnotherCompany()
    {
        await Seed.StoryRowAsync(World.UmbraCompany, World.UmbraProject, "STK-900", "Umbra's story", Cancellation);
        var issues = Api.Issues(World.Manager.Token);

        var included = await issues.IncludeRawAsync("STK-900", Cancellation);
        var excluded = await issues.ExcludeRawAsync("STK-900", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(included.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), included.Content);
            Assert.That(excluded.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), excluded.Content);
        });
    }

    [Test, Category("AC9"), Category("AC8"), Category("TP-052")]
    public async Task Should_Answer422_When_TheIssueHasNoStack()
    {
        var key = await Flow.StoryAsync("No stack");

        var response = await Api.Issues(World.Member.Token).IncludeRawAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-needs-stack"));
        });
    }

    [Test, Category("AC9"), Category("AC6"), Category("TP-052")]
    public async Task Should_Answer422_When_TheIssueIsAnEpic()
    {
        var epic = await Flow.IssueAsync("Epic", "A programme");

        var response = await Api.Issues(World.Member.Token).IncludeRawAsync(epic, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("epic-has-no-stack"));
        });
    }

    [Test, Category("AC9"), Category("TP-052")]
    public async Task Should_Answer422ReleaseFrozen_When_TheIssueIsInACutReleaseAndIsIncludedOrExcluded()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var cut = await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, Cancellation);
        var key = await Flow.StoryAsync("Frozen with the cut");
        await Flow.PlaceAsync(key, backend.Stack, cut, null);
        var issues = Api.Issues(World.Member.Token);

        var included = await issues.IncludeRawAsync(key, Cancellation);
        var excluded = await issues.ExcludeRawAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(included.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), included.Content);
            Assert.That(ApiClient.Deserialize<Problem>(included).Type, Is.EqualTo("release-frozen"));
            Assert.That(excluded.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), excluded.Content);
            Assert.That(ApiClient.Deserialize<Problem>(excluded).Type, Is.EqualTo("release-frozen"));
        });
    }

    [Test, Category("AC9"), Category("TP-052")]
    public async Task Should_Answer422ReleaseFrozen_When_TheIssueIsInAClosedReleaseAndIsIncluded()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var closed = await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, LastYear.AddDays(2), Cancellation);
        var key = await Flow.StoryAsync("Shipped");
        await Flow.PlaceAsync(key, backend.Stack, closed, LastYear.AddDays(1));

        var response = await Api.Issues(World.Member.Token).IncludeRawAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-frozen"));
        });
    }
}
