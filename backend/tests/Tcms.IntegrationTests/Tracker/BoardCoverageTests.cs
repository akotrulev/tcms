using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// Which boards show each status, and which statuses none of them do: the report that replaced the refusal of a partial board. Ports
/// the Java <c>tracker.board.BoardCoverageTest</c> (plan 030 Q2).
/// </summary>
[TestFixture]
public sealed class BoardCoverageTests : InProcessTest
{
    private BoardFlow boards = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "BCOV", "Board Coverage Project", Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.Manager, [project], Cancellation);
        boards = new BoardFlow(new TrackerServices(App, company), manager, project, Cancellation);
    }

    [Test]
    public async Task Should_CoverEveryStatus_When_TheProjectIsFreshlySeeded()
    {
        var matrix = await boards.CoverageAsync();

        Assert.Multiple(() =>
        {
            Assert.That(matrix.Uncovered, Is.Empty);
            Assert.That(
                matrix.Rows.Select(row => row.Status.Name),
                Is.EqualTo(new[] { "New", "Refining", "To do", "Working", "In review", "Done" }));
        });
    }

    [Test]
    public async Task Should_NameBothBoardsInStripOrder_When_TwoBoardsShareAStatus()
    {
        var matrix = await boards.CoverageAsync();

        var claims = matrix.Rows.ToDictionary(row => row.Status.Name, row => row.Claims);
        Assert.Multiple(() =>
        {
            Assert.That(claims["To do"].Select(claim => claim.BoardName), Is.EqualTo(new[] { "Board", "Refinement" }));
            Assert.That(claims["To do"].Select(claim => claim.ColumnName).First(), Is.EqualTo("To do"));
            Assert.That(claims["Done"].Select(claim => claim.BoardName), Is.EqualTo(new[] { "Board" }));
            Assert.That(claims["New"].Select(claim => claim.BoardName), Is.EqualTo(new[] { "Refinement" }));
        });
    }

    [Test]
    public async Task Should_NameTheColumnOfEachClaim_When_AStatusIsFolded()
    {
        var matrix = await boards.CoverageAsync();

        var toDo = matrix.Rows.Single(row => row.Status.Name == "To do");

        Assert.That(
            toDo.Claims.Select(claim => (claim.BoardName, claim.ColumnName)),
            Is.EqualTo(new[] { ("Board", "To do"), ("Refinement", "Ready") }));
    }

    [Test]
    public async Task Should_ReportTheStatusUncovered_When_ItsOnlyColumnIsRemoved()
    {
        await boards.RemoveColumnAsync("Board", "In review");

        var matrix = await boards.CoverageAsync();

        var claims = matrix.Rows.ToDictionary(row => row.Status.Name, row => row.Claims);
        Assert.Multiple(() =>
        {
            Assert.That(matrix.Uncovered.Select(status => status.Name), Is.EqualTo(new[] { "In review" }));
            Assert.That(claims["In review"], Is.Empty);
            Assert.That(matrix.Rows, Has.Count.EqualTo(6));
            Assert.That(claims["To do"].Select(claim => claim.BoardName), Is.EqualTo(new[] { "Board", "Refinement" }));
        });
    }

    [Test]
    public async Task Should_StayAFactAboutTheProject_When_ABoardIsDeleted()
    {
        await boards.DeleteNamedAsync("Refinement");

        var matrix = await boards.CoverageAsync();

        Assert.Multiple(() =>
        {
            Assert.That(matrix.Rows, Has.Count.EqualTo(6));
            Assert.That(matrix.Uncovered.Select(status => status.Name), Is.EqualTo(new[] { "New", "Refining" }));
        });
    }
}
