using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tracker.Boards;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The board rules the database cannot hold: a column's default is one it claims, a status is claimed once, and the last board stays.
/// A board may claim a subset. Ports the Java <c>tracker.board.BoardConfigServiceTest</c> (plan 030 Q2).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class BoardConfigServiceTests : DotnetOnlyTest
{
    private Guid company;
    private Guid project;
    private BoardFlow boards = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "BCFG", "Board Config Project", Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
        boards = new BoardFlow(new TrackerServices(App, company), manager, project, Cancellation);
    }

    [Test]
    public async Task Should_StoreTheBoard_When_ItLeavesAStatusUnclaimed()
    {
        var statuses = await boards.StatusesAsync();
        var shown = statuses.Where(status => status.Name != "Blocked").ToList();

        var stored = await boards.CreatedAsync(BoardInputs.PerStatus("Partial", SwimlaneBy.NONE, shown));

        var summary = (await boards.BoardsAsync()).Single(board => board.Name == "Partial");
        Assert.Multiple(() =>
        {
            Assert.That(stored.Columns, Has.Count.EqualTo(10));
            Assert.That(stored.Columns.Select(column => column.Name), Has.None.EqualTo("Blocked"));
            Assert.That(summary.StatusCount, Is.EqualTo(10));
        });
    }

    [Test]
    public async Task Should_ClaimASubset_When_TheBoardsAreTheSeededOnes()
    {
        var statuses = await boards.StatusesAsync();

        var seeded = await boards.BoardsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(statuses, Has.Count.EqualTo(11));
            Assert.That(seeded.Select(board => board.Name), Is.EqualTo(new[] { "PM board", "Dev board", "QA board" }));
            Assert.That(seeded.Select(board => board.StatusCount), Is.EqualTo(new[] { 6, 6, 5 }));
        });
    }

    [Test]
    public async Task Should_RefuseTheBoard_When_AColumnDefaultsToAStatusItDoesNotClaim()
    {
        var statuses = await boards.StatusesAsync();
        var done = BoardInputs.StatusId(statuses, "Done");
        var columns = BoardInputs.PerStatus("Wrong default", SwimlaneBy.NONE, statuses).Columns
            .Select(column => column.Name == "New" ? column with { DefaultStatusId = done } : column)
            .ToList();

        var gate = await boards.CreateAsync(new BoardInput(columns, "Wrong default", SwimlaneBy.NONE));

        var refused = TrackerAnswers.Arm<BoardConfigOutcome.Unprocessable, BoardConfigOutcome>(gate);
        Assert.That(refused.Detail, Does.Contain("New"));
    }

    [Test]
    public async Task Should_RefuseTheBoard_When_TwoColumnsClaimOneStatus()
    {
        var statuses = await boards.StatusesAsync();
        var columns = BoardInputs.PerStatus("Twice", SwimlaneBy.NONE, statuses).Columns
            .Append(BoardInputs.Column("New again", statuses, null, "New"))
            .ToList();

        var gate = await boards.CreateAsync(new BoardInput(columns, "Twice", SwimlaneBy.NONE));

        var refused = TrackerAnswers.Arm<BoardConfigOutcome.Unprocessable, BoardConfigOutcome>(gate);
        Assert.That(refused.Detail, Does.Contain("New"));
    }

    [Test]
    public async Task Should_RefuseTheDelete_When_ItIsTheProjectsLastBoard()
    {
        var seeded = await boards.BoardsAsync();
        await boards.DeleteNamedAsync("QA board");
        await boards.DeleteNamedAsync("Dev board");

        var gate = await boards.DeleteAsync(seeded.Single(board => board.Name == "PM board").Id);

        var refused = TrackerAnswers.Arm<BoardConfigOutcome.Unprocessable, BoardConfigOutcome>(gate);
        Assert.Multiple(() =>
        {
            Assert.That(seeded, Has.Count.EqualTo(3));
            Assert.That(refused.Title, Does.Contain("at least one board"));
        });
    }

    [Test]
    public async Task Should_LoseNoIssue_When_ABoardIsDeleted()
    {
        await new IssueRows(Seed, company, project, "BCFG", Cancellation).TaskAsync("board lens fixture");
        var rows = new TrackerProbe(Postgres.OwnerConnectionString);
        var before = await rows.IssueCountAsync(company, project, Cancellation);
        var extra = await boards.CreatedAsync(BoardInputs.Coarse(await boards.StatusesAsync()));

        await boards.DeletedAsync(extra.Id);

        var after = await rows.IssueCountAsync(company, project, Cancellation);
        var remaining = await boards.BoardsAsync();
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(1));
            Assert.That(after, Is.EqualTo(1));
            Assert.That(remaining, Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task Should_PutItRightOfEveryBoard_When_ABoardIsCreated()
    {
        await boards.CreatedAsync(BoardInputs.Coarse(await boards.StatusesAsync()));

        var listed = await boards.BoardsAsync();

        Assert.That(listed.Select(board => board.Name), Is.EqualTo(new[] { "PM board", "Dev board", "QA board", "Coarse" }));
    }

    [Test]
    public async Task Should_KeepEachColumnsIdAndTakeTheArrayOrder_When_ColumnsAreRotated()
    {
        var before = await boards.CreatedAsync(BoardInputs.Coarse(await boards.StatusesAsync()));
        var rotated = BoardInputs.Kept([.. before.Columns.Skip(1), .. before.Columns.Take(1)]);

        var after = await boards.UpdatedAsync(before.Id, new BoardInput(rotated, "Coarse", SwimlaneBy.NONE));

        Assert.Multiple(() =>
        {
            Assert.That(after.Columns.Select(column => column.Name), Is.EqualTo(new[] { "In flight", "Done", "Not started" }));
            Assert.That(after.Columns.Select(column => column.Position), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(
                after.Columns.Select(column => column.Id),
                Is.EquivalentTo(before.Columns.Select(column => column.Id)),
                "a column carrying an id is kept, never recreated");
        });
    }
}
