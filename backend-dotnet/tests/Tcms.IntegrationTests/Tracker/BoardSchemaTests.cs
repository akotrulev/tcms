using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>V5</c>'s schema, checked by running it: the status claim, the seed function's blocks, the fractional rank and the trigger that
/// follows a status out. Ports the Java <c>tracker.board.BoardSchemaTest</c> (plan 030 Q2), reading as the superuser: a count of zero
/// from a role under row-level security would mean the policy works, not that nothing was seeded.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class BoardSchemaTests : DotnetOnlyTest
{
    private Guid company;
    private Guid project;
    private SqlSession session = null!;
    private BoardSchemaRows rows = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "BSC", "Board Schema Product", Cancellation);
        session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        rows = new BoardSchemaRows(session, Ids, company, project, Cancellation);
    }

    [TearDown]
    public async Task CloseTheSession() => await session.DisposeAsync();

    [Test]
    public async Task Should_RefuseTheClaim_When_ASecondColumnClaimsAStatusTheFirstHolds()
    {
        var board = await rows.BoardIdAsync("PM board");
        var claimed = await rows.FirstClaimedStatusAsync(board);
        var spare = await rows.ColumnAsync(board, "Duplicate", 99, claimed);

        var refused = Assert.ThrowsAsync<PostgresException>(() => rows.ClaimAsync(board, spare, claimed));

        Assert.That(refused!.ConstraintName, Is.EqualTo("uq_board_column_status"), refused.MessageText);
    }

    [Test]
    public async Task Should_ClaimEveryStatusAcrossItsBoards_When_AProjectIsNew()
    {
        var pm = await rows.BoardIdAsync("PM board");

        var columns = await rows.ColumnCountAsync(pm);
        var claims = await rows.ClaimCountAsync(pm);
        var unclaimed = await rows.UnclaimedStatusCountAsync();

        Assert.Multiple(() =>
        {
            Assert.That(columns, Is.EqualTo(6), "the PM board's columns");
            Assert.That(claims, Is.EqualTo(6), "every column of the PM board claims exactly one status");
            Assert.That(unclaimed, Is.Zero, "statuses no board of the project claims");
        });
    }

    [TestCase("classification_dimension", 1)]
    [TestCase("case_status", 7)]
    [TestCase("configuration", 1)]
    [TestCase("doc_space", 1)]
    [TestCase("project_key_sequence", 1)]
    [TestCase("issue_status", 11)]
    [TestCase("issue_type", 6)]
    [TestCase("board", 3)]
    [TestCase("issue_transition", 21)]
    public async Task Should_SeedTheBlock_When_AProjectIsSeeded(string table, int expected)
    {
        var seeded = await rows.RowsOfProjectAsync(table);

        Assert.That(seeded, Is.EqualTo(expected), table);
    }

    [Test]
    public async Task Should_RewriteNeitherNeighbour_When_AnIssueIsRankedBetweenThem()
    {
        var above = await rows.IssueAsync(101, 1024m);
        var below = await rows.IssueAsync(102, 2048m);

        await rows.IssueAsync(103, 1536m);
        var deep = await rows.IssueAsync(104, 1024.000000000001m);

        var ranks = new[] { await rows.RankOfAsync(above), await rows.RankOfAsync(below), await rows.RankOfAsync(deep) };
        Assert.That(ranks, Is.EqualTo(new[] { 1024m, 2048m, 1024.000000000001m }));
    }

    [Test]
    public async Task Should_TakeTheNextRankOfItsProject_When_AnIssueIsInsertedWithoutOne()
    {
        await rows.IssueAsync(201, 4096m);
        var next = await rows.IssueAsync(202, null);
        var otherCompany = await Seed.TrackerCompanyAsync(Cancellation);
        var otherProject = await Seed.TrackerProjectAsync(otherCompany, "BST", "Other Product", Cancellation);
        var other = new BoardSchemaRows(session, Ids, otherCompany, otherProject, Cancellation);

        var first = await other.IssueAsync(203, null);

        var ranks = new[] { await rows.RankOfAsync(next), await other.RankOfAsync(first) };
        Assert.That(ranks, Is.EqualTo(new[] { 5120m, 1024m }));
    }

    [Test]
    public async Task Should_TakeItsColumnAndOnlyIt_When_AStatusLeavesTheWorkflow()
    {
        var board = await rows.BoardIdAsync("PM board");
        var refining = await rows.StatusIdAsync("Refining");

        await rows.RetireStatusAsync("Refining");

        var defaulting = await rows.ColumnsDefaultingToAsync(board, refining);
        var columns = await rows.ColumnCountAsync(board);
        Assert.Multiple(() =>
        {
            Assert.That(defaulting, Is.Zero, "the column that claimed only the departing status goes with it");
            Assert.That(columns, Is.EqualTo(5), "six columns become five");
        });
    }

    [Test]
    public async Task Should_KeepTheFoldedColumnAndRepointIt_When_ItsDefaultStatusLeaves()
    {
        var board = await rows.BoardIdAsync("Dev board");
        var inProgress = await rows.StatusIdAsync("In progress");
        var inReview = await rows.StatusIdAsync("In review");
        var folded = await rows.ColumnAsync(board, "In flight", 90, inProgress);
        await rows.MoveClaimsAsync(board, folded, inProgress, inReview);

        await rows.RetireStatusAsync("In progress");

        var exists = await rows.ColumnExistsAsync(folded);
        var repointed = await rows.DefaultStatusOfAsync(folded);
        var claims = await rows.ClaimCountAsync(board, inReview);
        Assert.Multiple(() =>
        {
            Assert.That(exists, Is.EqualTo(1), "the folded column still holds In review");
            Assert.That(repointed, Is.EqualTo(inReview), "and defaults to the earliest status it still claims");
            Assert.That(claims, Is.EqualTo(1), "In review is still claimed by this board");
        });
    }
}
