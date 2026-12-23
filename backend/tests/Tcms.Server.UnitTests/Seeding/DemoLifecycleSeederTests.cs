using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Cases;
using Tcms.Repository.Proposals;
using Tcms.Repository.Suites;
using Tcms.Server.Seeding;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoLifecycleSeederTests
{
    private ContentWorld world = null!;

    [SetUp]
    public void SetUp() => world = new ContentWorld();

    [TearDown]
    public async Task TearDown() => await world.DisposeAsync();

    [Test]
    public async Task Should_LeaveTwoInReviewAndOneADraft_When_TheProjectIsFull()
    {
        await SeedAsync(DemoSeedPlan.Depth.Full);

        Assert.That(world.Report.Render(), Does.Contain("2 cases approved, 2 in review, 1 left as a draft"));
        await world.CaseStatuses.Received(4).SetStatusAsync(
            Fixed.Cast.Engineer, Fixed.Project, Arg.Any<Guid>(), new CaseStatusBody("IN_REVIEW"), Arg.Any<CancellationToken>());
        await world.CaseStatuses.Received(2).SetStatusAsync(
            Fixed.Cast.Lead, Fixed.Project, Arg.Any<Guid>(), new CaseStatusBody("APPROVED"), Arg.Any<CancellationToken>());
        await world.CaseStatuses.DidNotReceive().SetStatusAsync(
            Arg.Any<Guid>(), Arg.Any<Guid>(), Ids.Of("e"), Arg.Any<CaseStatusBody>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_ApproveEverySuiteButTheLast_When_Seeding()
    {
        await SeedAsync(DemoSeedPlan.Depth.Partial);

        Assert.That(world.Report.Render(), Does.Contain("4 cases approved, 0 in review"));
        await world.SuiteStatuses.Received(1).SetStatusAsync(
            Fixed.Cast.Lead, Fixed.Project, Ids.Of("first"), new SuiteStatusBody("APPROVED"), Arg.Any<CancellationToken>());
        await world.SuiteStatuses.DidNotReceive().SetStatusAsync(
            Arg.Any<Guid>(), Arg.Any<Guid>(), Ids.Of("last"), Arg.Any<SuiteStatusBody>(), Arg.Any<CancellationToken>());
        await world.Proposals.DidNotReceiveWithAnyArgs().FileAsync(default, default, default, default, default);
    }

    [Test]
    public async Task Should_AssignCommentAndEndorse_When_AReviewIsOpen()
    {
        world.Reviews.FindForSubjectAsync(default, default, default, default, default)
            .ReturnsForAnyArgs([Views.Of<Review>(new { id = Ids.Of("review") })]);

        await SeedAsync(DemoSeedPlan.Depth.Full);

        await world.Reviews.Received(2).FindForSubjectAsync(
            Fixed.Cast.Lead, Fixed.Project, ReviewSubjectType.Case, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await world.Reviews.Received(2).AssignAsync(
            Fixed.Cast.Engineer, Fixed.Project, Ids.Of("review"), new ReviewAssignmentBody(Fixed.Cast.Lead, null),
            Arg.Any<CancellationToken>());
        await world.Reviews.Received(2).CommentAsync(
            Fixed.Cast.Lead, Fixed.Project, Ids.Of("review"), Arg.Any<ReviewCommentBody>(), Arg.Any<CancellationToken>());
        await world.Reviews.Received(2).RecordAsync(
            Fixed.Cast.Tester, Fixed.Project, Ids.Of("review"), Arg.Any<ReviewParticipationBody>(), Arg.Any<CancellationToken>());
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Should_WriteNothingOnAReview_When_TheMoveOpenedNone(bool hidden)
    {
        world.Reviews.FindForSubjectAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(hidden ? null : []);

        await SeedAsync(DemoSeedPlan.Depth.Full);

        await world.Reviews.DidNotReceiveWithAnyArgs().AssignAsync(default, default, default, default, default);
    }

    [Test]
    public async Task Should_ReportTheProposal_When_ItIsFiled()
    {
        world.Proposals.FileAsync(default, default, default, default, default).ReturnsForAnyArgs(new ProposalWrite.Filed(
            new AiProposalView(
                default, default, null, "t", null, "GROUNDED", "SELF", [], null, "PENDING", default, null, false, null, null, null,
                null, null, null)));

        await SeedAsync(DemoSeedPlan.Depth.Full);

        Assert.That(world.Report.Render(), Does.Contain("1 AI proposal awaiting a decision"));
    }

    private Task SeedAsync(DemoSeedPlan.Depth depth) => world.Get<DemoLifecycleSeeder>().SeedAsync(
        Fixed.Cast,
        new DemoSeedPlan.ProjectSpec("WEB", "Web", "A project", depth, false),
        Fixed.Project,
        new DemoRepository(
            new OrderedDictionary<string, Guid> { ["first"] = Ids.Of("first"), ["last"] = Ids.Of("last") },
            [.. new[] { "a", "b", "c", "d", "e" }.Select(title => ContentWorld.Case(title))]),
        world.Report,
        "label",
        CancellationToken.None);
}
