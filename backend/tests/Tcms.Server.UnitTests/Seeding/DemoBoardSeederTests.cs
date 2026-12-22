using NSubstitute;
using Tcms.Project;
using Tcms.Http.Contract;
using Tcms.Server.Seeding;
using Tcms.Tracker;
using Tcms.Tracker.Issues;
using Tcms.Tracker.PullRequests;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoBoardSeederTests
{
    private IWorkflowService workflows = null!;
    private IIssueWriteService issues = null!;
    private ITransitionService transitions = null!;
    private IIssueBlockService blocks = null!;
    private IPullRequestSeed pullRequests = null!;
    private DemoSeedReport report = null!;
    private DemoBoardSeeder seeder = null!;

    [SetUp]
    public void SetUp()
    {
        workflows = Substitute.For<IWorkflowService>();
        issues = Substitute.For<IIssueWriteService>();
        transitions = Substitute.For<ITransitionService>();
        blocks = Substitute.For<IIssueBlockService>();
        pullRequests = Substitute.For<IPullRequestSeed>();
        report = new DemoSeedReport();
        seeder = new DemoBoardSeeder(workflows, issues, transitions, blocks, pullRequests, Substitute.For<IProjectClassification>(), Fixed.MidDecember);
        Workflow("Task");
        issues.CreateAsync(default, default!, default, default).ReturnsForAnyArgs(call =>
            new IssueWrite.Created(Views.Of<Issue>(new { key = call.Arg<IssueBody>()?.Title })));
        transitions.MoveAsync(default, default!, default, default).ReturnsForAnyArgs(Moved());
    }

    [Test]
    public async Task Should_CreateSixCardsAlternatingAgentEligibility_When_TheProjectIsFull()
    {
        var keys = await SeedAsync(full: true);

        Assert.That(keys, Has.Count.EqualTo(6));
        await issues.Received(3).CreateAsync(
            Ids.Of("lead"), Arg.Is<IssueBody>(body => body.AgentEligible == true), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await issues.Received(1).CreateAsync(
            Ids.Of("lead"),
            Arg.Is<IssueBody>(body => body.DueDate == new DateOnly(2026, 12, 24) && body.Priority == Priority.HIGH),
            "demo-seed:" + Fixed.Project + ":card:Automate the gift-card checkout case",
            Arg.Any<CancellationToken>());
        await transitions.ReceivedWithAnyArgs(4).MoveAsync(default, default!, default, default);
    }

    [Test]
    public async Task Should_CreateOneUnmovedCard_When_TheProjectIsPartial()
    {
        var keys = await SeedAsync(full: false);

        Assert.That(keys, Is.EqualTo(new[] { "Triage the offline queue failures" }));
        await transitions.DidNotReceiveWithAnyArgs().MoveAsync(default, default!, default, default);
    }

    [Test]
    public async Task Should_WalkTheLine_When_TheDirectMoveIsRefused()
    {
        var refused = new TrackerGate<TransitionOutcome>.Allowed(new TransitionOutcome.NotAllowed("To do", "Done"));
        transitions.MoveAsync(default, default!, default, default).ReturnsForAnyArgs(Moved());
        transitions.MoveAsync(default, "Move the nightly run to the new agent pool", Ids.Of("Done"), default)
            .ReturnsForAnyArgs(refused, Moved());
        transitions.MoveAsync(
                Arg.Any<Guid>(), "Move the nightly run to the new agent pool", Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(refused, Moved(), Moved(), Moved());

        await SeedAsync(full: true);

        await transitions.Received(6).MoveAsync(
            Arg.Any<Guid>(), "Move the nightly run to the new agent pool", Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_MoveTheBlockedCardToWorkingAndMarkIt_When_TheProjectIsFull()
    {
        await SeedAsync(full: true);

        await transitions.Received(1).MoveAsync(
            Ids.Of("lead"), "Automate the gift-card checkout case", Ids.Of("Working"), Arg.Any<CancellationToken>());
        await blocks.Received(1).BlockAsync(
            Ids.Of("lead"), "Automate the gift-card checkout case", "The sandbox does not support partial captures yet.",
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_LinkAPullRequestToFourCardsAndLeaveOneWaiting_When_TheProjectIsFull()
    {
        await SeedAsync(full: true);

        await pullRequests.ReceivedWithAnyArgs(4).LinkAsync(default!, default!, default);
        await pullRequests.Received(1).LinkAsync(
            "Review the release test plan",
            Arg.Is<SeededPullRequest>(pull => pull.Number == 103 && pull.State == PullRequestState.MERGED && pull.Delivers),
            Arg.Any<CancellationToken>());
        await pullRequests.Received(1).WaitAsync(
            "Review the release test plan", MergeWaitingReason.NEEDS_SECOND_PERSON, Arg.Any<CancellationToken>());
        await pullRequests.ReceivedWithAnyArgs(1).WaitAsync(default!, default, default);
    }

    [Test]
    public async Task Should_LinkNoPullRequest_When_TheProjectIsPartial()
    {
        await SeedAsync(full: false);

        await pullRequests.DidNotReceiveWithAnyArgs().LinkAsync(default!, default!, default);
    }

    [Test]
    public async Task Should_MarkNoOtherCard_When_TheProjectIsFull()
    {
        await SeedAsync(full: true);

        await blocks.ReceivedWithAnyArgs(1).BlockAsync(default, default!, default, default);
    }

    [Test]
    public async Task Should_StopAtTheFirstRefusal_When_WalkingTheLine()
    {
        transitions.MoveAsync(default, default!, default, default).ReturnsForAnyArgs(new TrackerGate<TransitionOutcome>.Denied());

        var keys = await SeedAsync(full: true);

        Assert.That(keys, Has.Count.EqualTo(6));
        await transitions.Received(2).MoveAsync(
            Arg.Any<Guid>(), "Move the nightly run to the new agent pool", Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_LeaveOutTheKey_When_AnIssueIsNotCreated()
    {
        issues.CreateAsync(default, default!, default, default).ReturnsForAnyArgs(new IssueWrite.Forbidden());

        Assert.That(await SeedAsync(full: true), Is.Empty);
    }

    [Test]
    public async Task Should_NoteAndSeedNothing_When_TheWorkflowIsUnreadable()
    {
        workflows.WorkflowAsync(default, default, default).ReturnsForAnyArgs((ProjectWorkflow?)null);

        var keys = await SeedAsync(full: true);

        Assert.Multiple(() =>
        {
            Assert.That(keys, Is.Empty);
            Assert.That(report.Render(), Does.Contain("workflow was unreadable"));
        });
    }

    [Test]
    public async Task Should_NoteAndSeedNothing_When_ThereIsNoTaskType()
    {
        Workflow("Bug");

        var keys = await SeedAsync(full: true);

        Assert.Multiple(() =>
        {
            Assert.That(keys, Is.Empty);
            Assert.That(report.Render(), Does.Contain("has no Task type"));
        });
    }

    private static TrackerGate<TransitionOutcome> Moved() =>
        new TrackerGate<TransitionOutcome>.Allowed(new TransitionOutcome.Moved(Views.Of<Issue>(new { })));

    private void Workflow(string type)
    {
        string[] line = ["New", "Refining", "To do", "Working", "In review", "Done"];
        workflows.WorkflowAsync(default, default, default).ReturnsForAnyArgs(Views.Of<ProjectWorkflow>(new
        {
            types = new[] { new { id = Ids.Of(type), name = type } },
            statuses = line.Select((name, position) => new { id = Ids.Of(name), name, position }).ToArray(),
        }));
    }

    private Task<IReadOnlyList<string>> SeedAsync(bool full) =>
        seeder.IssuesAsync(Fixed.Cast, Fixed.Project, full, report, "label", CancellationToken.None);
}
