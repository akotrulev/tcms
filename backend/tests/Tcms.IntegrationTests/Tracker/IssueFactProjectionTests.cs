using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>issue_fact</c>, the mirror reporting reads, and the only module that may write it. Ports the Java
/// <c>tracker.IssueFactProjectionTest</c> (plan 030 Q1).
/// </summary>
/// <remarks>
/// The projection has no endpoint, so the class runs on the .NET host: issues are filed and moved over HTTP, and each test calls
/// <c>IIssueFactProjection</c> for itself. The Java's source check is <see cref="Should_WriteIssueFactOnlyFromTheTracker_When_TheSourceIsRead"/>.
/// </remarks>
[TestFixture]
public sealed class IssueFactProjectionTests : InProcessTest
{
    private Guid company;
    private Guid project;
    private ApiClient api = null!;
    private string lead = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "FCTA", "Fact Project", Cancellation);
        var leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.Manager, [project], Cancellation);
        lead = await HostSession.ForAsync(Postgres.OwnerConnectionString, leadId, company, Cancellation);
        api = ApiClient.ForHost(App);
    }

    [TearDown]
    public void DisposeTheClient() => api?.Dispose();

    private TrackerProbe Rows => new(Postgres.OwnerConnectionString);

    private IssueFlow Flow => new(api.Issues(lead), Rows, company, project, Cancellation);

    private TrackerProjections Projections => new(App);

    [Test]
    public async Task Should_WriteIssueFactOnlyFromTheTracker_When_TheSourceIsRead()
    {
        var sources = RepositoryFiles.FilesUnder("backend/src", "*.cs");

        var writers = await RepositoryFiles.WritersOfAsync("issue_fact", sources, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(sources, Has.Count.GreaterThan(200), "the sources are linked into the test output");
            Assert.That(writers.Where(path => !path.StartsWith("backend/src/Tcms.Tracker/", StringComparison.Ordinal)), Is.Empty);
            Assert.That(writers, Has.Count.LessThanOrEqualTo(1), "one writer");
        });
    }

    [Test]
    public async Task Should_CarryTypeLevelAndCounting_When_AStoryBecomesAFact()
    {
        var key = await Flow.FiledAsync("Story", "Passkeys");

        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        var fact = await Rows.FactAsync(company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(fact.IssueKey, Is.EqualTo(key));
            Assert.That(fact.Title, Is.EqualTo("Passkeys"));
            Assert.That(fact.TypeName, Is.EqualTo("Story"));
            Assert.That(fact.TypeLevel, Is.EqualTo("STORY"));
            Assert.That(fact.CountsTowardCompletion, Is.True);
            Assert.That(fact.CreatedAt, Is.Not.EqualTo(default(DateTimeOffset)));
            Assert.That(fact.StatusEnteredAt, Is.Not.EqualTo(default(DateTimeOffset)));
            Assert.That(fact.DoneAt, Is.Null);
            Assert.That(fact.ReleaseAssignedAt, Is.Null);
        });
    }

    [Test]
    public async Task Should_GiveAnEpicItsOwnStatusKind_When_ItsStoryMoves()
    {
        var epic = await Flow.FiledAsync("Epic", "Authentication");
        var story = await Flow.FiledAsync("Story", "Passkeys", epic);
        await Flow.MoveThroughAsync(story, "Refining", "Ready to develop", "In progress");
        await Projections.RefreshIssueFactsAsync(company, Cancellation);
        var before = await Rows.FactAsync(company, epic, Cancellation);

        await Flow.MoveThroughAsync(epic, "Refining", "Ready to develop", "In progress");
        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        var after = await Rows.FactAsync(company, epic, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before.StatusKind, Is.EqualTo("NOT_STARTED"));
            Assert.That(before.StatusName, Is.EqualTo("New"));
            Assert.That(after.StatusKind, Is.EqualTo("IN_PROGRESS"));
            Assert.That(after.StatusName, Is.EqualTo("In progress"));
        });
    }

    [Test]
    public async Task Should_LeaveTheEpicOpen_When_AllItsStoriesAreDone()
    {
        var epic = await Flow.FiledAsync("Epic", "Authentication");
        var story = await Flow.FiledAsync("Story", "Passkeys", epic);
        await Flow.WalkToDoneAsync(story);

        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        var fact = await Rows.FactAsync(company, epic, Cancellation);
        Assert.That(fact.StatusKind, Is.EqualTo("NOT_STARTED"));
    }

    [Test]
    public async Task Should_AgreeWithTheEndpoint_When_AnEpicsStatusIsProjected()
    {
        var epic = await Flow.FiledAsync("Epic", "Authentication");
        var story = await Flow.FiledAsync("Story", "Passkeys", epic);
        await Flow.MoveThroughAsync(story, "Refining", "Ready to develop", "In progress");
        await Flow.MoveAsync(epic, "Refining");

        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        var served = await api.Issues(lead).GetAsync(epic, Cancellation);
        var fact = await Rows.FactAsync(company, epic, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(fact.StatusKind, Is.EqualTo(served.Status.Kind.ToString()));
            Assert.That(fact.StatusName, Is.EqualTo(served.Status.Name));
        });
    }

    [Test]
    public async Task Should_RollASubTaskUpToItsStorysEpic_When_TheFactsAreWritten()
    {
        var epic = await Flow.FiledAsync("Epic", "Authentication");
        var story = await Flow.FiledAsync("Story", "Passkeys", epic);
        var subTask = await Flow.FiledAsync("Sub-task", "Wire the ceremony", story);
        var orphan = await Flow.FiledAsync("Story", "Unscheduled");

        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        var fact = await Rows.FactAsync(company, subTask, Cancellation);
        var orphanFact = await Rows.FactAsync(company, orphan, Cancellation);
        var epicId = await Rows.IssueIdAsync(company, epic, Cancellation);
        var storyId = await Rows.IssueIdAsync(company, story, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(fact.EpicId, Is.EqualTo(epicId));
            Assert.That(fact.ParentId, Is.EqualTo(storyId));
            Assert.That(orphanFact.EpicId, Is.Null);
        });
    }

    [Test]
    public async Task Should_KeepDoneAt_When_AReopenedIssueIsClosedAndProjectedAgain()
    {
        var story = await Flow.FiledAsync("Story", "Passkeys");
        await Flow.WalkToDoneAsync(story);
        await Seed.BackdateIssueInstantsAsync(company, story, Cancellation);
        await Projections.RefreshIssueFactsAsync(company, Cancellation);
        var first = await Rows.FactAsync(company, story, Cancellation);
        await Seed.PutIssueInStatusAsync(company, project, story, "Ready to deploy", Cancellation);

        await Flow.MoveAsync(story, "Done");
        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        var second = await Rows.FactAsync(company, story, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(first.DoneAt, Is.Not.Null);
            Assert.That(second.DoneAt, Is.EqualTo(first.DoneAt));
        });
    }

    [Test]
    public async Task Should_MirrorTheDeletionRatherThanRemoveTheRow_When_AnIssueIsDeleted()
    {
        var story = await Flow.FiledAsync("Story", "Passkeys");
        await Projections.RefreshIssueFactsAsync(company, Cancellation);
        var deleted = await api.Issues(lead).DeleteRawAsync(story, Cancellation);
        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);

        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        var fact = await Rows.FactAsync(company, story, Cancellation);
        Assert.That(fact.DeletedAt, Is.Not.Null);
    }

    [Test]
    public async Task Should_KeepOneRowPerIssue_When_TheProjectionRunsTwice()
    {
        await Flow.FiledAsync("Story", "Passkeys");

        await Projections.RefreshIssueFactsAsync(company, Cancellation);
        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        Assert.That(await Rows.FactCountAsync(company, Cancellation), Is.EqualTo(1));
    }

    [Test]
    public async Task Should_ProjectTheStackAndTheMomentTheWorkWentIn_When_AnIssueIsTargetedIncludedAndExcluded()
    {
        var stack = await Seed.StackRowAsync(company, project, "Backend", 5, null, Cancellation);
        await Seed.OpenReleaseRowAsync(company, project, stack, "2.4.0", null, Cancellation);
        var story = await Flow.FiledAsync("Story", "Passkeys");
        var issues = api.Issues(lead);

        await issues.UpdateAsync(story, new CaseBody().With("stackId", stack).With("release", "TARGET"), Cancellation);
        await Projections.RefreshIssueFactsAsync(company, Cancellation);
        var targeting = await Rows.FactAsync(company, story, Cancellation);
        await issues.IncludeAsync(story, Cancellation);
        await Projections.RefreshIssueFactsAsync(company, Cancellation);
        var included = await Rows.FactAsync(company, story, Cancellation);
        await issues.ExcludeAsync(story, Cancellation);
        await Projections.RefreshIssueFactsAsync(company, Cancellation);
        var excluded = await Rows.FactAsync(company, story, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(targeting.StackId, Is.EqualTo(stack));
            Assert.That(targeting.ReleaseAssignedAt, Is.Not.Null);
            Assert.That(targeting.ReleaseIncludedAt, Is.Null);
            Assert.That(included.ReleaseIncludedAt, Is.Not.Null);
            Assert.That(included.ReleaseAssignedAt, Is.EqualTo(targeting.ReleaseAssignedAt), "moving in does not restamp the assignment");
            Assert.That(excluded.ReleaseIncludedAt, Is.Null);
            Assert.That(excluded.ReleaseAssignedAt, Is.EqualTo(targeting.ReleaseAssignedAt));
        });
    }

    [Test]
    public async Task Should_ClearTheStackAndBothMoments_When_TheStackIsCleared()
    {
        var stack = await Seed.StackRowAsync(company, project, "Backend", 5, null, Cancellation);
        await Seed.OpenReleaseRowAsync(company, project, stack, "2.4.0", null, Cancellation);
        var story = await Flow.FiledAsync("Story", "Passkeys");
        var issues = api.Issues(lead);
        await issues.UpdateAsync(story, new CaseBody().With("stackId", stack).With("release", "TARGET"), Cancellation);
        await issues.IncludeAsync(story, Cancellation);
        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        await issues.UpdateAsync(story, new CaseBody().With("stackId", null), Cancellation);
        await Projections.RefreshIssueFactsAsync(company, Cancellation);

        var fact = await Rows.FactAsync(company, story, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(fact.StackId, Is.Null);
            Assert.That(fact.ReleaseAssignedAt, Is.Null);
            Assert.That(fact.ReleaseIncludedAt, Is.Null);
        });
    }
}
