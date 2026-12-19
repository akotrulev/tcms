using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// A status added after the boards exist joins its neighbour's column on each board that shows the neighbour; with no neighbour it is
/// a new last column everywhere. Ports the Java <c>tracker.board.StatusClaimTest</c> (plan 030 Q2).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class StatusClaimTests : DotnetOnlyTest
{
    private BoardFlow boards = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "SCLM", "Status Claim Project", Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
        boards = new BoardFlow(new TrackerServices(App, company), manager, project, Cancellation);
    }

    [Test]
    public async Task Should_JoinTheNeighboursColumn_When_AStatusIsInsertedAfterInReview()
    {
        await boards.InsertStatusAsync("Awaiting merge", IssueStatusKind.IN_PROGRESS, "In review");

        var dev = await boards.ColumnsClaimingAsync("Dev board", "Awaiting merge");
        var pm = await boards.ColumnsClaimingAsync("PM board", "Awaiting merge");
        var qa = await boards.ColumnsClaimingAsync("QA board", "Awaiting merge");

        Assert.Multiple(() =>
        {
            Assert.That(dev.FirstOrDefault(), Is.EqualTo("In review"));
            Assert.That(pm, Is.Empty, "the PM board does not show In review");
            Assert.That(qa, Is.Empty);
        });
    }

    [Test]
    public async Task Should_ClaimItOncePerBoard_When_AStatusIsInserted()
    {
        await boards.InsertStatusAsync("Awaiting merge", IssueStatusKind.IN_PROGRESS, "In review");

        var dev = await boards.ColumnsClaimingAsync("Dev board", "Awaiting merge");

        Assert.That(dev, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Should_AddALastColumnOnEveryBoard_When_TheStatusHasNoNeighbour()
    {
        var pm = await boards.BoardNamedAsync("PM board");
        var dev = await boards.BoardNamedAsync("Dev board");
        var qa = await boards.BoardNamedAsync("QA board");

        await boards.InsertStatusAsync("On hold externally", IssueStatusKind.IN_PROGRESS, null);

        var after = new[]
        {
            await boards.BoardNamedAsync("PM board"),
            await boards.BoardNamedAsync("Dev board"),
            await boards.BoardNamedAsync("QA board"),
        };
        Assert.Multiple(() =>
        {
            Assert.That(
                after.Select(board => board.Columns.Single(column => column.Statuses.Any(status => status.Name == "On hold externally")).Name),
                Has.All.EqualTo("On hold externally"));
            Assert.That(after.Select(board => board.Columns.Last().Name), Has.All.EqualTo("On hold externally"));
            Assert.That(
                after.Select(board => board.Columns.Count),
                Is.EqualTo(new[] { pm.Columns.Count + 1, dev.Columns.Count + 1, qa.Columns.Count + 1 }));
        });
    }

    [Test]
    public async Task Should_LandOnBothBoards_When_TheNeighbourIsSharedByTwo()
    {
        await boards.InsertStatusAsync("Awaiting env", IssueStatusKind.IN_PROGRESS, "Ready for test");

        var dev = await boards.ColumnsClaimingAsync("Dev board", "Awaiting env");
        var qa = await boards.ColumnsClaimingAsync("QA board", "Awaiting env");
        var pm = await boards.ColumnsClaimingAsync("PM board", "Awaiting env");

        Assert.Multiple(() =>
        {
            Assert.That(dev.FirstOrDefault(), Is.EqualTo("Ready for test"));
            Assert.That(qa.FirstOrDefault(), Is.EqualTo("Ready for test"));
            Assert.That(pm, Is.Empty);
        });
    }
}
