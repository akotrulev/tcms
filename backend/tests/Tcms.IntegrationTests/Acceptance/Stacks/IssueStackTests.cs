using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC6, AC7, AC8 and AC10 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c>: the stack an issue carries, who may set it,
/// which release it can target, and what a change of stack does to its release (TP-044–TP-048, TP-053–TP-056). The stack arrives on the
/// issue endpoints, so each test is red until B3 (the old service ignores <c>stackId</c> and <c>release</c>), and the arms that
/// arrange a stack through SQL stay independent of B2. A <c>stackId</c> of another project is a <c>400</c> on the field in the contract,
/// not the test plan's 404 (TP-077): <c>ReleaseIsolationTests</c> carries it.
/// </summary>
[TestFixture]
public sealed class IssueStackTests : StacksTest
{
    private static readonly DateTimeOffset LastYear = new(2025, 6, 1, 9, 0, 0, TimeSpan.Zero);

    [TestCase("Story")]
    [TestCase("Task")]
    [TestCase("Bug")]
    [TestCase("Spike")]
    [TestCase("Sub-task")]
    [Category("AC6"), Category("TP-044")]
    public async Task Should_CarryTheStack_When_AMemberCreatesTheIssueWithIt(string type)
    {
        var backend = await Flow.StackAsync("Backend");
        var body = await Flow.BodyAsync(type, "Tagged at birth");

        var created = await Api.Issues(World.Member.Token).CreateAsync(body.With("stackId", backend.Stack), Cancellation);

        var listed = await Api.Issues(World.Member.Token).ListAsync(World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(created.StackId, Is.EqualTo(backend.Stack));
            Assert.That(created.Stack?.Name, Is.EqualTo("Backend"));
            Assert.That(created.Release, Is.Null, "a stack alone targets no release");
            Assert.That(listed.Single(row => row.Key == created.Key).Stack?.Name, Is.EqualTo("Backend"));
        });
    }

    [TestCase("Story")]
    [TestCase("Task")]
    [TestCase("Bug")]
    [TestCase("Spike")]
    [TestCase("Sub-task")]
    [Category("AC6"), Category("TP-044")]
    public async Task Should_SetAndClearTheStack_When_AMemberEditsTheIssue(string type)
    {
        var backend = await Flow.StackAsync("Backend");
        var created = await Api.Issues(World.Member.Token).CreateAsync(await Flow.BodyAsync(type, "Tagged later"), Cancellation);

        var set = await Api.Issues(World.Member.Token).UpdateAsync(created.Key, new CaseBody().With("stackId", backend.Stack), Cancellation);
        var cleared = await Api.Issues(World.Member.Token).UpdateAsync(created.Key, new CaseBody().With("stackId", null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Stack, Is.Null);
            Assert.That(set.Stack?.Name, Is.EqualTo("Backend"));
            Assert.That(cleared.Stack, Is.Null);
            Assert.That(cleared.StackId, Is.Null);
        });
    }

    [Test, Category("AC6"), Category("TP-045")]
    public async Task Should_Answer422AndCreateNothing_When_AnEpicIsCreatedWithAStack()
    {
        var backend = await Flow.StackAsync("Backend");
        var before = await TrackerRows.IssueCountAsync(World.Company, World.Project, Cancellation);
        var body = await Flow.BodyAsync("Epic", "A whole programme");

        var response = await Api.Issues(World.Member.Token).CreateRawAsync(body.With("stackId", backend.Stack), null, Cancellation);

        var after = await TrackerRows.IssueCountAsync(World.Company, World.Project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("epic-has-no-stack"));
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC6"), Category("TP-045")]
    public async Task Should_Answer422AndLeaveTheEpicAlone_When_AnEpicIsEditedToCarryAStack()
    {
        var backend = await Flow.StackAsync("Backend");
        var epic = await Flow.IssueAsync("Epic", "A whole programme");

        var response = await Api.Issues(World.Member.Token).UpdateRawAsync(epic, new CaseBody().With("stackId", backend.Stack), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, epic, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("epic-has-no-stack"));
            Assert.That(placement.StackId, Is.Null);
        });
    }

    [Test, Category("AC6"), Category("AC14"), Category("TP-046")]
    public async Task Should_Answer422_When_AnArchivedStackIsSet()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        var key = await Flow.StoryAsync("Wants the archived stack");

        var response = await Api.Issues(World.Member.Token).UpdateRawAsync(key, new CaseBody().With("stackId", legacy), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("stack-archived"));
            Assert.That(placement.StackId, Is.Null);
        });
    }

    [Test, Category("AC6"), Category("AC14"), Category("TP-046")]
    public async Task Should_KeepTheArchivedStackAndAllowOtherEdits_When_TheIssueAlreadyCarriedIt()
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        var key = await Flow.TaggedStoryAsync("Carries it already", legacy);

        var retitled = await Api.Issues(World.Member.Token).UpdateAsync(key, new CaseBody().With("title", "Retitled"), Cancellation);
        var cleared = await Api.Issues(World.Member.Token).UpdateAsync(key, new CaseBody().With("stackId", null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(retitled.Title, Is.EqualTo("Retitled"));
            Assert.That(retitled.Stack?.Name, Is.EqualTo("Legacy"), "an edit that does not name the stack leaves it");
            Assert.That(cleared.Stack, Is.Null);
        });
    }

    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC7"), Category("TP-047")]
    public async Task Should_SetAndClearTheStackLikeAMember_When_TheCallerIsAnAssistantOrACiCredential(string actor)
    {
        var backend = await Flow.StackAsync("Backend");
        var issues = Api.Issues(Actor(actor).Token);
        var created = await issues.CreateAsync((await Flow.BodyAsync("Story", "Filed by a credential")).With("stackId", backend.Stack), Cancellation);

        var cleared = await issues.UpdateAsync(created.Key, new CaseBody().With("stackId", null), Cancellation);
        var set = await issues.UpdateAsync(created.Key, new CaseBody().With("stackId", backend.Stack), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Stack?.Name, Is.EqualTo("Backend"));
            Assert.That(cleared.Stack, Is.Null);
            Assert.That(set.Stack?.Name, Is.EqualTo("Backend"));
        });
    }

    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC7"), Category("TP-047")]
    public async Task Should_RefuseAnEpicLikeAMember_When_TheCallerIsAnAssistantOrACiCredential(string actor)
    {
        var backend = await Flow.StackAsync("Backend");
        var body = await Flow.BodyAsync("Epic", "Not for a stack");

        var response = await Api.Issues(Actor(actor).Token).CreateRawAsync(body.With("stackId", backend.Stack), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("epic-has-no-stack"));
        });
    }

    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC7"), Category("TP-047")]
    public async Task Should_RefuseAnArchivedStackLikeAMember_When_TheCallerIsAnAssistantOrACiCredential(string actor)
    {
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        var key = await Flow.StoryAsync("Wants the archived stack");

        var response = await Api.Issues(Actor(actor).Token).UpdateRawAsync(key, new CaseBody().With("stackId", legacy), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("stack-archived"));
        });
    }

    [Test, Category("AC8"), Category("TP-048")]
    public async Task Should_Answer422_When_AnIssueWithNoStackIsGivenARelease()
    {
        var key = await Flow.StoryAsync("No stack yet");

        var response = await Api.Issues(World.Member.Token).UpdateRawAsync(key, new CaseBody().With("release", "TARGET"), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-needs-stack"));
            Assert.That(placement.ReleaseId, Is.Null);
        });
    }

    [Test, Category("AC8"), Category("TP-048")]
    public async Task Should_Answer422_When_AnIssueIsCreatedTargetingAReleaseWithNoStack()
    {
        var body = await Flow.BodyAsync("Story", "Targets nothing");

        var response = await Api.Issues(World.Member.Token).CreateRawAsync(body.With("release", "TARGET"), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-needs-stack"));
        });
    }

    [Test, Category("AC8"), Category("TP-048")]
    public async Task Should_TargetTheStacksOwnOpenRelease_When_TwoStacksHoldOneVersion()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "2.4.0");
        var body = await Flow.BodyAsync("Story", "Needs the frontend release");

        var created = await Api.Issues(World.Member.Token).CreateAsync(
            body.With("stackId", frontend.Stack).With("release", "TARGET"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Release?.Id, Is.EqualTo(frontend.Release));
            Assert.That(created.Release?.Id, Is.Not.EqualTo(backend.Release));
            Assert.That(created.ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING));
        });
    }

    [Test, Category("AC8"), Category("TP-048")]
    public async Task Should_LeaveTheRelease_When_NoneIsSent()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Targeting now", backend);

        var left = await Api.Issues(World.Member.Token).UpdateAsync(key, new CaseBody().With("release", "NONE"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(left.Release, Is.Null);
            Assert.That(left.ReleaseState, Is.Null);
            Assert.That(left.Stack?.Name, Is.EqualTo("Backend"), "leaving the release keeps the stack");
        });
    }

    [TestCase("Member")]
    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC10"), Category("TP-053")]
    public async Task Should_MoveATargetingIssueToTheNewStacksOpenRelease_When_TheStackChanges(string actor)
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.1.0");
        var key = await Flow.TargetingStoryAsync("Moves stack", backend);

        var moved = await Api.Issues(Actor(actor).Token).UpdateAsync(key, new CaseBody().With("stackId", frontend.Stack), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(moved.Stack?.Name, Is.EqualTo("Frontend"));
            Assert.That(moved.Release?.Id, Is.EqualTo(frontend.Release));
            Assert.That(moved.ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING));
            Assert.That(placement.ReleaseId, Is.EqualTo(frontend.Release));
            Assert.That(placement.IncludedAt, Is.Null);
        });
    }

    [TestCase("Member")]
    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC10"), Category("TP-053")]
    public async Task Should_MoveAnIncludedIssueStillIn_When_TheStackChanges(string actor)
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.1.0");
        var key = await Flow.IncludedStoryAsync("Moves stack, in", backend);

        var moved = await Api.Issues(Actor(actor).Token).UpdateAsync(key, new CaseBody().With("stackId", frontend.Stack), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(moved.Release?.Id, Is.EqualTo(frontend.Release));
            Assert.That(moved.ReleaseState, Is.EqualTo(IssueReleaseState.IN));
        });
    }

    [TestCase("Member")]
    [TestCase("MemberAssistant")]
    [TestCase("Ci")]
    [Category("AC10"), Category("TP-054")]
    public async Task Should_ClearTheReleaseAndLowerItsCount_When_TheStackIsCleared(string actor)
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.TargetingStoryAsync("Leaves the plan", backend);
        await Flow.TargetingStoryAsync("Stays", backend);

        var cleared = await Api.Issues(Actor(actor).Token).UpdateAsync(key, new CaseBody().With("stackId", null), Cancellation);

        var release = await Api.Releases(World.Manager.Token).GetAsync(backend.Release, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(cleared.Stack, Is.Null);
            Assert.That(cleared.Release, Is.Null);
            Assert.That(cleared.ReleaseState, Is.Null);
            Assert.That(release.TargetingCount, Is.EqualTo(1), "the old release's counts dropped by one");
        });
    }

    [Test, Category("AC10"), Category("TP-054")]
    public async Task Should_GainNoRelease_When_AStackChangesOnAnIssueWithNone()
    {
        var backend = await Flow.StackAsync("Backend");
        var frontend = await Flow.StackAsync("Frontend");
        var key = await Flow.TaggedStoryAsync("Tagged only", backend.Stack);

        var moved = await Api.Issues(World.Member.Token).UpdateAsync(key, new CaseBody().With("stackId", frontend.Stack), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(moved.Stack?.Name, Is.EqualTo("Frontend"));
            Assert.That(moved.Release, Is.Null);
        });
    }

    [Test, Category("AC10"), Category("AC14"), Category("TP-055")]
    public async Task Should_Answer422AndChangeNothing_When_TheNewStackIsArchived()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var legacy = await Flow.ArchivedStackAsync("Legacy");
        var key = await Flow.TargetingStoryAsync("Stays put", backend);

        var response = await Api.Issues(World.Member.Token).UpdateRawAsync(key, new CaseBody().With("stackId", legacy), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("stack-archived"));
            Assert.That(placement.StackId, Is.EqualTo(backend.Stack));
            Assert.That(placement.ReleaseId, Is.EqualTo(backend.Release));
        });
    }

    [Test, Category("AC10"), Category("TP-055")]
    public async Task Should_Answer422AndChangeNothing_When_TheIssueIsInACutRelease()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var frontend = await Flow.StackAsync("Frontend", "1.1.0");
        var cut = await Seed.CutReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, Cancellation);
        var key = await Flow.StoryAsync("Frozen with the cut");
        await Flow.PlaceAsync(key, backend.Stack, cut, LastYear.AddDays(-1));

        var response = await Api.Issues(World.Member.Token).UpdateRawAsync(key, new CaseBody().With("stackId", frontend.Stack), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-frozen"));
            Assert.That(placement.StackId, Is.EqualTo(backend.Stack));
            Assert.That(placement.ReleaseId, Is.EqualTo(cut));
        });
    }

    [Test, Category("AC10"), Category("TP-055")]
    public async Task Should_Answer422AndChangeNothing_When_TheIssueIsInAClosedRelease()
    {
        var backend = await Flow.StackAsync("Backend", "2.5.0");
        var closed = await Seed.ClosedReleaseRowAsync(World.Company, World.Project, backend.Stack, "2.4.0", LastYear, LastYear.AddDays(3), Cancellation);
        var key = await Flow.StoryAsync("Shipped");
        await Flow.PlaceAsync(key, backend.Stack, closed, LastYear.AddDays(-1));

        var response = await Api.Issues(World.Member.Token).UpdateRawAsync(key, new CaseBody().With("release", "NONE"), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-frozen"));
            Assert.That(placement.ReleaseId, Is.EqualTo(closed));
        });
    }

    [Test, Category("AC10"), Category("TP-055")]
    public async Task Should_LeaveTheTasksWhereTheyAre_When_AStorysStackChanges()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var frontend = await Flow.StackAsync("Frontend", "1.1.0");
        var story = await Flow.TargetingStoryAsync("Has a task", backend);
        var task = await Flow.IssueAsync("Sub-task", "Its task", story);
        await Flow.PlaceAsync(task, backend.Stack, backend.Release, null);

        await Api.Issues(World.Member.Token).UpdateAsync(story, new CaseBody().With("stackId", frontend.Stack), Cancellation);

        var placement = await StackRows.PlacementAsync(World.Company, task, Cancellation);
        var storyPlacement = await StackRows.PlacementAsync(World.Company, story, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(storyPlacement.StackId, Is.EqualTo(frontend.Stack), "the story itself moved");
            Assert.That(placement.StackId, Is.EqualTo(backend.Stack), "OQ9: no cascade is stated, so none happens");
            Assert.That(placement.ReleaseId, Is.EqualTo(backend.Release));
        });
    }

    [Test, Category("AC6"), Category("AC9"), Category("TP-056")]
    public async Task Should_RecordTheChangeInTheIssuesHistory_When_StackAndReleaseChange()
    {
        var backend = await Flow.StackAsync("Backend", "2.4.0");
        var key = await Flow.StoryAsync("History");
        var id = await TrackerRows.IssueIdAsync(World.Company, key, Cancellation);
        var issues = Api.Issues(World.Member.Token);
        var start = await StackRows.AuditEventsAboutAsync(World.Company, id, Cancellation);

        await issues.UpdateAsync(key, new CaseBody().With("stackId", backend.Stack), Cancellation);
        var afterStack = await StackRows.AuditEventsAboutAsync(World.Company, id, Cancellation);
        await issues.UpdateAsync(key, new CaseBody().With("release", "TARGET"), Cancellation);
        var afterTarget = await StackRows.AuditEventsAboutAsync(World.Company, id, Cancellation);
        await issues.IncludeAsync(key, Cancellation);
        var afterInclude = await StackRows.AuditEventsAboutAsync(World.Company, id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(afterStack, Is.GreaterThan(start), "setting the stack is a recorded change");
            Assert.That(afterTarget, Is.GreaterThan(afterStack), "targeting is a recorded change");
            Assert.That(afterInclude, Is.GreaterThan(afterTarget), "moving in is a recorded change");
        });
    }
}
