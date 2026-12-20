using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>POST /issues/{key}/transitions</c>: the move and the refusals. Ports the Java <c>tracker.TransitionEndpointTest</c> (plan 030 Q1).
/// </summary>
/// <remarks>
/// The seeded workflow is an allow-list (a line, plus Rework and Blocked), an epic moves like a story, <c>doneAt</c> survives a reopen
/// and Blocked remembers where it was entered from. One case is added: the anonymous <c>401</c>.
/// </remarks>
[TestFixture]
public sealed class TransitionEndpointTests : ApiTest
{
    private Guid company;
    private Guid project;
    private string lead = string.Empty;
    private string member = string.Empty;
    private Guid storyType;
    private Guid epicType;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "MOVA", "Move Project", Cancellation);
        var leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.Manager, [project], Cancellation);
        var memberId = await Seed.TrackerMemberAsync(company, "M. Member", RoleIds.Member, [project], Cancellation); // 034: was Viewer. A Member, who now moves cards: no project role lacks issue:write.
        lead = await IssuedSessionAsync(leadId, company);
        member = await IssuedSessionAsync(memberId, company);
        storyType = await TrackerRows.TypeIdAsync(company, project, "Story", Cancellation);
        epicType = await TrackerRows.TypeIdAsync(company, project, "Epic", Cancellation);
    }

    private IssueFlow Flow => new(Api.Issues(lead), TrackerRows, company, project, Cancellation);

    [Test]
    public async Task Should_AcceptTheMove_When_TheWorkflowAllowsIt()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);

        var moved = await Flow.MoveAsync(created.Key, "Refining");

        Assert.Multiple(() =>
        {
            Assert.That(moved.Status.Name, Is.EqualTo("Refining"));
            Assert.That(moved.Status.Kind, Is.EqualTo(IssueStatusKind.NOT_STARTED));
        });
    }

    [Test]
    public async Task Should_RefuseWithTheReasonAndLeaveTheIssue_When_TheWorkflowHasNoRowForThePair()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Flow.MoveAsync(created.Key, "Refining");

        var response = await Api.Issues(lead).TransitionRawAsync(created.Key, await Flow.StatusIdAsync("Done"), Cancellation);

        var read = await Api.Issues(lead).GetAsync(created.Key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("from Refining to Done"));
            Assert.That(read.Status.Name, Is.EqualTo("Refining"), "the card does not move");
        });
    }

    [Test]
    public async Task Should_MoveAnEpicAlongTheWorkflow_When_ItIsAsked()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epicType, "Authentication"), Cancellation);

        var moved = await Flow.MoveAsync(created.Key, "Refining");

        var offered = moved.AllowedTransitions.Select(status => status.Name).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(moved.Status.Name, Is.EqualTo("Refining"));
            Assert.That(offered, Does.Contain("Ready to develop"));
            Assert.That(offered, Does.Contain("Blocked"));
        });
    }

    [Test]
    public async Task Should_RefuseAnEpicThePairsAStoryIsRefused_When_TheWorkflowHasNoRow()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epicType, "Authentication"), Cancellation);

        var response = await Api.Issues(lead).TransitionRawAsync(created.Key, await Flow.StatusIdAsync("Done"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("from New to Done"));
        });
    }

    [Test]
    public async Task Should_RefuseBlocked_When_TheIssueIsDoneEvenWithAPairForIt()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Flow.WalkToDoneAsync(created.Key);
        await Seed.AllowIssueMoveAsync(company, project, "Done", "Blocked", Cancellation);

        var response = await Api.Issues(lead).TransitionRawAsync(created.Key, await Flow.StatusIdAsync("Blocked"), Cancellation);

        var read = await Api.Issues(lead).GetAsync(created.Key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("Finished work cannot be blocked"));
            Assert.That(read.Status.Name, Is.EqualTo("Done"));
            Assert.That(read.BlockedFromStatus, Is.Null);
        });
    }

    [Test]
    public async Task Should_KeepTheFirstDoneAt_When_AReopenedIssueIsClosedAgain()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Flow.WalkToReadyToDeployAsync(created.Key);
        await Flow.MoveAsync(created.Key, "Done");
        await Seed.BackdateIssueInstantsAsync(company, created.Key, Cancellation);
        var done = await Api.Issues(lead).GetAsync(created.Key, Cancellation);
        await Seed.PutIssueInStatusAsync(company, project, created.Key, "Ready to deploy", Cancellation);

        var reclosed = await Flow.MoveAsync(created.Key, "Done");

        Assert.Multiple(() =>
        {
            Assert.That(done.DoneAt, Is.Not.Null);
            Assert.That(reclosed.DoneAt, Is.EqualTo(done.DoneAt));
        });
    }

    [Test]
    public async Task Should_MoveStatusEnteredAt_When_ATransitionIsAccepted()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Seed.BackdateIssueInstantsAsync(company, created.Key, Cancellation);
        var before = (await Api.Issues(lead).GetAsync(created.Key, Cancellation)).StatusEnteredAt;

        var moved = await Flow.MoveAsync(created.Key, "Refining");

        Assert.That(moved.StatusEnteredAt, Is.Not.EqualTo(before));
    }

    [Test]
    public async Task Should_AcceptTheMove_When_TheIssueIsAlreadyInThatStatus()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Flow.MoveAsync(created.Key, "Refining");

        var again = await Flow.MoveAsync(created.Key, "Refining");

        Assert.That(again.Status.Name, Is.EqualTo("Refining"));
    }

    [Test]
    public async Task Should_Answer400_When_TheStatusIsNoStatusOfTheProject()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);

        var response = await Api.Issues(lead).TransitionRawAsync(created.Key, Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
    }

    [Test]
    public async Task Should_AcceptTheMove_When_AMemberMovesACard()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);

        var response = await Api.Issues(member).TransitionRawAsync(created.Key, await Flow.StatusIdAsync("Refining"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Should_Answer404_When_TheIssueDoesNotExist()
    {
        var response = await Api.Issues(lead).TransitionRawAsync("MOVA-99999", await Flow.StatusIdAsync("Refining"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_RecordTheOriginAndOfferOnlyIt_When_AnIssueIsBlocked()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Flow.MoveThroughAsync(created.Key, "Refining", "Ready to develop", "In progress");

        var blocked = await Flow.MoveAsync(created.Key, "Blocked");

        Assert.Multiple(() =>
        {
            Assert.That(blocked.Status.Name, Is.EqualTo("Blocked"));
            Assert.That(blocked.Status.Blocking, Is.True);
            Assert.That(blocked.BlockedFromStatus?.Name, Is.EqualTo("In progress"), "the status it was leaving");
            Assert.That(blocked.AllowedTransitions.Select(status => status.Name), Is.EqualTo(new[] { "In progress" }));
        });
    }

    [Test]
    public async Task Should_ReturnToTheOriginAndForgetIt_When_AnIssueIsUnblocked()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Flow.MoveThroughAsync(created.Key, "Refining", "Ready to develop", "In progress", "Blocked");

        var back = await Flow.MoveAsync(created.Key, "In progress");

        Assert.Multiple(() =>
        {
            Assert.That(back.Status.Name, Is.EqualTo("In progress"));
            Assert.That(back.BlockedFromStatus, Is.Null);
        });
    }

    [Test]
    public async Task Should_RefuseAnyOtherTarget_When_TheIssueIsBlocked()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Flow.MoveThroughAsync(created.Key, "Refining", "Ready to develop", "In progress", "Blocked");

        var response = await Api.Issues(lead).TransitionRawAsync(created.Key, await Flow.StatusIdAsync("In review"), Cancellation);

        var read = await Api.Issues(lead).GetAsync(created.Key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("from Blocked to In review"));
            Assert.That(read.Status.Name, Is.EqualTo("Blocked"));
        });
    }

    [Test]
    public async Task Should_RememberWhicheverStatusItLeft_When_AnIssueIsBlockedFromAnotherOne()
    {
        var created = await Api.Issues(lead).CreateAsync(IssueBodies.New(project, storyType, "Passkeys"), Cancellation);
        await Flow.MoveAsync(created.Key, "Refining");

        var blocked = await Flow.MoveAsync(created.Key, "Blocked");
        var back = await Flow.MoveAsync(created.Key, "Refining");

        Assert.Multiple(() =>
        {
            Assert.That(blocked.BlockedFromStatus?.Name, Is.EqualTo("Refining"));
            Assert.That(back.Status.Name, Is.EqualTo("Refining"));
        });
    }

    [Test]
    public async Task Should_Answer401_When_TheCallerIsAnonymous()
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(Method.Post, "/api/v1/issues/MOVA-1/transitions", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
