using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What V21 and V22 make the database hold of the three-column board (plan 037 B2; TP-012): one status per role per project, the
/// role and board-kind CHECKs, and the Blocked mark's two columns set together with a reason of 1 to 500 characters. Read and written as
/// the superuser, past every policy, because the subject is the constraints.
/// </summary>
[TestFixture]
public sealed class BoardMarksSchemaTests : InProcessTest
{
    private Guid company;
    private Guid project;
    private SqlSession session = null!;
    private BoardSchemaRows rows = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "BMS", "Board Marks Product", Cancellation);
        session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        rows = new BoardSchemaRows(session, Ids, company, project, Cancellation);
    }

    [TearDown]
    public async Task CloseTheSession() => await session.DisposeAsync();

    private Task InsertStatusAsync(string name, string? role) =>
        session.ExecuteAsync(
            """INSERT INTO issue_status (id, company_id, project_id, name, kind, "position", role) VALUES (@id, @company, @project, @name, 'DONE', 9, @role)""",
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("project", project),
            ("name", name),
            ("role", (object?)role ?? DBNull.Value));

    private Task BlockAsync(Guid issue, string? blockedAt, string? reason) =>
        session.ExecuteAsync(
            "UPDATE issue SET blocked_at = CAST(@at AS timestamptz), blocked_reason = @reason WHERE id = @id",
            Cancellation,
            ("id", issue),
            ("at", (object?)blockedAt ?? DBNull.Value),
            ("reason", (object?)reason ?? DBNull.Value));

    [Test]
    public async Task Should_RefuseASecondStatusWithTheSameRole_When_TheProjectHoldsOne()
    {
        var refused = Assert.ThrowsAsync<PostgresException>(() => InsertStatusAsync("Shipped", "DONE"));

        Assert.That(refused!.ConstraintName, Is.EqualTo("uq_issue_status_role"), refused.MessageText);
        Assert.That(
            await session.SingleAsync<long>(
                "SELECT count(*) FROM issue_status WHERE project_id = @project AND role = 'DONE'", Cancellation, ("project", project)),
            Is.EqualTo(1));
    }

    [Test]
    public async Task Should_AcceptAnyNumberOfStatusesWithNoRole_When_TheyAreInsertedBesideTheSeededOnes()
    {
        await InsertStatusAsync("Parked", null);
        await InsertStatusAsync("Won't do", null);

        Assert.That(
            await session.SingleAsync<long>(
                "SELECT count(*) FROM issue_status WHERE project_id = @project AND role IS NULL", Cancellation, ("project", project)),
            Is.EqualTo(4), "New and Refining from the seed, and the two inserted");
    }

    [Test]
    public async Task Should_AcceptTheSameRoleInAnotherProject_When_EachProjectHoldsOne()
    {
        var other = await Seed.TrackerProjectAsync(company, "BMT", "Second Board Marks Product", Cancellation);

        Assert.That(
            await session.StringsAsync(
                "SELECT p.key || ':' || count(*) FROM issue_status s JOIN project p ON p.id = s.project_id WHERE s.role = 'DONE' AND p.id IN (@a, @b) GROUP BY p.key ORDER BY p.key",
                Cancellation, ("a", project), ("b", other)),
            Is.EqualTo(new[] { "BMS:1", "BMT:1" }));
    }

    [Test]
    public void Should_RefuseARoleOutsideTheFour_When_AStatusIsInserted()
    {
        var refused = Assert.ThrowsAsync<PostgresException>(() => InsertStatusAsync("Odd", "BLOCKED"));

        Assert.That(refused!.ConstraintName, Is.EqualTo("ck_issue_status_role"), refused.MessageText);
    }

    [Test]
    public async Task Should_RefuseABoardKindOutsideTheTwo_When_ABoardIsInserted()
    {
        var refused = Assert.ThrowsAsync<PostgresException>(() => session.ExecuteAsync(
            """INSERT INTO board (id, company_id, project_id, name, kind) VALUES (@id, @company, @project, 'Sideways', 'SIDEWAYS')""",
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("project", project)));

        Assert.That(refused!.ConstraintName, Is.EqualTo("ck_board_kind"), refused.MessageText);
        Assert.That(
            await session.StringsAsync(
                "SELECT name || ':' || kind FROM board WHERE project_id = @project ORDER BY \"position\"", Cancellation, ("project", project)),
            Is.EqualTo(new[] { "Board:BUILDING", "Refinement:REFINEMENT" }));
    }

    [TestCase("2026-12-20T10:00:00Z", null)]
    [TestCase(null, "Waiting on the vendor.")]
    public async Task Should_RefuseABlockedAtWithoutAReasonAndBack_When_OnlyOneIsSet(string? blockedAt, string? reason)
    {
        var issue = await rows.IssueAsync(1, 1m);

        var refused = Assert.ThrowsAsync<PostgresException>(() => BlockAsync(issue, blockedAt, reason));

        Assert.That(refused!.ConstraintName, Is.EqualTo("ck_issue_blocked_pair"), refused.MessageText);
    }

    [TestCase(0)]
    [TestCase(501)]
    public async Task Should_RefuseAReasonOutsideOneTo500Characters_When_TheIssueIsBlocked(int length)
    {
        var issue = await rows.IssueAsync(1, 1m);

        var refused = Assert.ThrowsAsync<PostgresException>(() => BlockAsync(issue, "2026-12-20T10:00:00Z", new string('x', length)));

        Assert.That(refused!.ConstraintName, Is.EqualTo("ck_issue_blocked_reason_length"), refused.MessageText);
    }

    [TestCase(1)]
    [TestCase(500)]
    public async Task Should_AcceptAReasonOfOneAndOf500Characters_When_TheIssueIsBlocked(int length)
    {
        var issue = await rows.IssueAsync(1, 1m);

        await BlockAsync(issue, "2026-12-20T10:00:00Z", new string('x', length));

        Assert.That(
            await session.SingleAsync<int>("SELECT char_length(blocked_reason) FROM issue WHERE id = @id", Cancellation, ("id", issue)),
            Is.EqualTo(length));
    }

    [Test]
    public async Task Should_AcceptAnIssueWithNoMark_When_BothColumnsAreNull()
    {
        var issue = await rows.IssueAsync(1, 1m);

        Assert.That(
            await session.SingleAsync<bool>(
                "SELECT blocked_at IS NULL AND blocked_reason IS NULL AND blocked_by IS NULL FROM issue WHERE id = @id",
                Cancellation, ("id", issue)),
            Is.True);
    }
}
