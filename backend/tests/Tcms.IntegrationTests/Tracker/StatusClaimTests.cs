using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// A status added after the boards exist joins its neighbour's column on each board that shows the neighbour; with no neighbour it is
/// a new last column everywhere. Ports the Java <c>tracker.board.StatusClaimTest</c> (plan 030 Q2).
/// </summary>
[TestFixture]
public sealed class StatusClaimTests : InProcessTest
{
    private BoardFlow boards = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "SCLM", "Status Claim Project", Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [project], Cancellation);
        boards = new BoardFlow(new TrackerServices(App, company), manager, project, Cancellation);
    }

    [Test]
    public async Task Should_JoinTheNeighboursColumn_When_AStatusIsInsertedAfterInReview()
    {
        await boards.InsertStatusAsync("Awaiting merge", IssueStatusKind.IN_PROGRESS, "In review");

        var building = await boards.ColumnsClaimingAsync("Board", "Awaiting merge");
        var refinement = await boards.ColumnsClaimingAsync("Refinement", "Awaiting merge");

        Assert.Multiple(() =>
        {
            Assert.That(building.FirstOrDefault(), Is.EqualTo("In review"));
            Assert.That(refinement, Is.Empty, "the Refinement board does not show In review");
        });
    }

    [Test]
    public async Task Should_ClaimItOncePerBoard_When_AStatusIsInserted()
    {
        await boards.InsertStatusAsync("Awaiting merge", IssueStatusKind.IN_PROGRESS, "In review");

        var building = await boards.ColumnsClaimingAsync("Board", "Awaiting merge");

        Assert.That(building, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Should_AddALastColumnOnEveryBoard_When_TheStatusHasNoNeighbour()
    {
        var building = await boards.BoardNamedAsync("Board");
        var refinement = await boards.BoardNamedAsync("Refinement");

        await boards.InsertStatusAsync("On hold externally", IssueStatusKind.IN_PROGRESS, null);

        var after = new[]
        {
            await boards.BoardNamedAsync("Board"),
            await boards.BoardNamedAsync("Refinement"),
        };
        Assert.Multiple(() =>
        {
            Assert.That(
                after.Select(board => board.Columns.Single(column => column.Statuses.Any(status => status.Name == "On hold externally")).Name),
                Has.All.EqualTo("On hold externally"));
            Assert.That(after.Select(board => board.Columns.Last().Name), Has.All.EqualTo("On hold externally"));
            Assert.That(
                after.Select(board => board.Columns.Count),
                Is.EqualTo(new[] { building.Columns.Count + 1, refinement.Columns.Count + 1 }));
        });
    }

    [Test]
    public async Task Should_LandOnBothBoards_When_TheNeighbourIsSharedByTwo()
    {
        await boards.InsertStatusAsync("Awaiting env", IssueStatusKind.IN_PROGRESS, "To do");

        var building = await boards.ColumnsClaimingAsync("Board", "Awaiting env");
        var refinement = await boards.ColumnsClaimingAsync("Refinement", "Awaiting env");

        Assert.Multiple(() =>
        {
            Assert.That(building.FirstOrDefault(), Is.EqualTo("To do"));
            Assert.That(refinement.FirstOrDefault(), Is.EqualTo("Ready"));
        });
    }
}
