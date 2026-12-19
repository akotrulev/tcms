using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// Which boards show each status, and which statuses none of them do: the report that replaced the refusal of a partial board. Ports
/// the Java <c>tracker.board.BoardCoverageTest</c> (plan 030 Q2).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class BoardCoverageTests : DotnetOnlyTest
{
    private BoardFlow boards = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "BCOV", "Board Coverage Project", Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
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
                Is.EqualTo(new[]
                {
                    "New", "Refining", "Ready to develop", "In progress", "In review", "Ready for test", "In test", "Ready to deploy",
                    "Done", "Rework", "Blocked",
                }));
        });
    }

    [Test]
    public async Task Should_NameBothBoardsInStripOrder_When_TwoBoardsShareAStatus()
    {
        var matrix = await boards.CoverageAsync();

        var claims = matrix.Rows.ToDictionary(row => row.Status.Name, row => row.Claims);
        Assert.Multiple(() =>
        {
            Assert.That(claims["Ready for test"].Select(claim => claim.BoardName), Is.EqualTo(new[] { "Dev board", "QA board" }));
            Assert.That(claims["Ready for test"].Select(claim => claim.ColumnName).First(), Is.EqualTo("Ready for test"));
            Assert.That(
                claims["Blocked"].Select(claim => claim.BoardName), Is.EqualTo(new[] { "PM board", "Dev board", "QA board" }));
            Assert.That(claims["Done"].Select(claim => claim.BoardName), Is.EqualTo(new[] { "PM board" }));
        });
    }

    [Test]
    public async Task Should_NameTheColumnOfEachClaim_When_AStatusIsFolded()
    {
        var matrix = await boards.CoverageAsync();

        var rework = matrix.Rows.Single(row => row.Status.Name == "Rework");

        Assert.That(
            rework.Claims.Select(claim => (claim.BoardName, claim.ColumnName)),
            Is.EqualTo(new[] { ("Dev board", "In progress"), ("QA board", "Rework") }));
    }

    [Test]
    public async Task Should_ReportTheStatusUncovered_When_ItsOnlyColumnIsRemoved()
    {
        await boards.RemoveColumnAsync("QA board", "In test");

        var matrix = await boards.CoverageAsync();

        var claims = matrix.Rows.ToDictionary(row => row.Status.Name, row => row.Claims);
        Assert.Multiple(() =>
        {
            Assert.That(matrix.Uncovered.Select(status => status.Name), Is.EqualTo(new[] { "In test" }));
            Assert.That(claims["In test"], Is.Empty);
            Assert.That(matrix.Rows, Has.Count.EqualTo(11));
            Assert.That(claims["Ready for test"].Select(claim => claim.BoardName), Is.EqualTo(new[] { "Dev board", "QA board" }));
        });
    }

    [Test]
    public async Task Should_StayAFactAboutTheProject_When_TwoBoardsAreDeleted()
    {
        await boards.DeleteNamedAsync("QA board");
        await boards.DeleteNamedAsync("Dev board");

        var matrix = await boards.CoverageAsync();

        Assert.Multiple(() =>
        {
            Assert.That(matrix.Rows, Has.Count.EqualTo(11));
            Assert.That(
                matrix.Uncovered.Select(status => status.Name),
                Is.EqualTo(new[] { "In progress", "In review", "Ready for test", "In test", "Rework" }));
        });
    }
}
