using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Provisioning;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The default workflow every project arrives with. Ports the Java <c>tracker.WorkflowSeedTest</c> (plan 030 Q1), reading as the
/// superuser: the seed's subject is what was written, past every policy.
/// </summary>
/// <remarks>
/// The Java's first test sweeps every project of its database. This database is shared with fixtures that rename and remove statuses,
/// so the sweep here is over the projects this test seeds, in two companies.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class WorkflowSeedTests : OperatorVerbTest
{
    private static readonly string[] SeededStatuses =
    [
        "New", "Refining", "Ready to develop", "In progress", "In review", "Ready for test", "In test", "Ready to deploy", "Done",
        "Rework", "Blocked",
    ];

    private const string StatusNamesSql = "SELECT name FROM issue_status WHERE project_id = @project ORDER BY \"position\"";

    private const string ClaimingBoardsSql =
        """
        SELECT b.name
          FROM board_column_status bcs
          JOIN board b ON b.id = bcs.board_id
          JOIN issue_status s ON s.id = bcs.status_id
         WHERE b.project_id = @project AND s.name = @status
         ORDER BY b."position"
        """;

    private Guid project;
    private Guid otherCompanysProject;

    [SetUp]
    public async Task SeedTheProjects()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "WFSA", "Workflow Product", Cancellation);
        var other = await Seed.TrackerCompanyAsync(Cancellation);
        otherCompanysProject = await Seed.TrackerProjectAsync(other, "WFSB", "Workflow Product", Cancellation);
    }

    [Test]
    public async Task Should_HaveTheElevenStatusesInOrder_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var first = await session.StringsAsync(StatusNamesSql, Cancellation, ("project", project));
        var second = await session.StringsAsync(StatusNamesSql, Cancellation, ("project", otherCompanysProject));

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(SeededStatuses));
            Assert.That(second, Is.EqualTo(SeededStatuses));
        });
    }

    [Test]
    public async Task Should_GiveEveryStatusItsKind_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var kinds = await session.StringsAsync(
            "SELECT name || '|' || kind FROM issue_status WHERE project_id = @project", Cancellation, ("project", project));

        Assert.That(kinds, Is.EquivalentTo(new[]
        {
            "New|NOT_STARTED", "Refining|NOT_STARTED", "Ready to develop|NOT_STARTED", "In progress|IN_PROGRESS",
            "In review|IN_PROGRESS", "Ready for test|IN_PROGRESS", "In test|IN_PROGRESS", "Ready to deploy|IN_PROGRESS",
            "Done|DONE", "Rework|IN_PROGRESS", "Blocked|IN_PROGRESS",
        }));
    }

    [Test]
    public async Task Should_MakeBlockedTheOneBlockingStatus_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var blocking = await session.StringsAsync(
            "SELECT name FROM issue_status WHERE project_id = @project AND blocking", Cancellation, ("project", project));

        Assert.That(blocking, Is.EqualTo(new[] { "Blocked" }));
    }

    [Test]
    public async Task Should_ReachDoneOnlyFromReadyToDeploy_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var reaching = await session.StringsAsync(
            """
            SELECT f.name FROM issue_transition tr
              JOIN issue_status f ON f.id = tr.from_status_id
              JOIN issue_status t ON t.id = tr.to_status_id
             WHERE tr.project_id = @project AND t.name = 'Done'
            """,
            Cancellation, ("project", project));

        Assert.That(reaching, Is.EqualTo(new[] { "Ready to deploy" }));
    }

    [Test]
    public async Task Should_AllowTwentyOneMoves_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var moves = await session.StringsAsync(
            """
            SELECT f.name || '>' || t.name FROM issue_transition tr
              JOIN issue_status f ON f.id = tr.from_status_id
              JOIN issue_status t ON t.id = tr.to_status_id
             WHERE tr.project_id = @project
            """,
            Cancellation, ("project", project));

        Assert.Multiple(() =>
        {
            Assert.That(moves, Has.Count.EqualTo(21));
            Assert.That(
                moves.Where(move => move.EndsWith(">Blocked", StringComparison.Ordinal)),
                Is.EquivalentTo(new[]
                {
                    "New>Blocked", "Refining>Blocked", "Ready to develop>Blocked", "In progress>Blocked", "In review>Blocked",
                    "Ready for test>Blocked", "In test>Blocked", "Ready to deploy>Blocked", "Rework>Blocked",
                }));
            Assert.That(moves.Where(move => move.StartsWith("Blocked>", StringComparison.Ordinal)), Is.Empty);
        });
    }

    [Test]
    public async Task Should_HaveThreeBoardsClaimingAllElevenStatuses_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var boards = await session.StringsAsync(
            "SELECT name FROM board WHERE project_id = @project ORDER BY \"position\", name", Cancellation, ("project", project));
        var claimed = await session.StringsAsync(
            "SELECT DISTINCT s.name FROM board_column_status bcs JOIN issue_status s ON s.id = bcs.status_id WHERE s.project_id = @project",
            Cancellation, ("project", project));
        var developing = await session.StringsAsync(ClaimingBoardsSql, Cancellation, ("project", project), ("status", "Ready to develop"));
        var testing = await session.StringsAsync(ClaimingBoardsSql, Cancellation, ("project", project), ("status", "Ready for test"));
        var deploying = await session.StringsAsync(ClaimingBoardsSql, Cancellation, ("project", project), ("status", "Ready to deploy"));
        var blocked = await session.StringsAsync(ClaimingBoardsSql, Cancellation, ("project", project), ("status", "Blocked"));
        var done = await session.StringsAsync(ClaimingBoardsSql, Cancellation, ("project", project), ("status", "Done"));

        Assert.Multiple(() =>
        {
            Assert.That(boards, Is.EqualTo(new[] { "PM board", "Dev board", "QA board" }));
            Assert.That(claimed, Is.EquivalentTo(SeededStatuses));
            Assert.That(developing, Is.EqualTo(new[] { "PM board", "Dev board" }));
            Assert.That(testing, Is.EqualTo(new[] { "Dev board", "QA board" }));
            Assert.That(deploying, Is.EqualTo(new[] { "PM board", "QA board" }));
            Assert.That(blocked, Is.EqualTo(new[] { "PM board", "Dev board", "QA board" }));
            Assert.That(done, Is.EqualTo(new[] { "PM board" }));
        });
    }

    [Test]
    public async Task Should_HaveTheWorkflowAtOnce_When_AProjectIsProvisioned()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var draft = CompanyDraft.For("wf-seed", Ids).WithFirstProject("WFS", "Workflow Seed Product");
        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);
        var created = provisioned.ProjectId ?? throw new AssertionException($"no first project was reported: {provisioned.Run}");

        var statuses = await session.StringsAsync(StatusNamesSql, Cancellation, ("project", created));
        var types = await session.StringsAsync("SELECT name FROM issue_type WHERE project_id = @project", Cancellation, ("project", created));

        Assert.Multiple(() =>
        {
            Assert.That(statuses, Is.EqualTo(SeededStatuses));
            Assert.That(types, Is.EquivalentTo(new[] { "Epic", "Story", "Task", "Bug", "Spike", "Sub-task" }));
        });
    }

    [Test]
    public async Task Should_PutTheTwoTasksAtTheirLevels_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var levels = await session.StringsAsync(
            "SELECT name || '|' || level FROM issue_type WHERE project_id = @project", Cancellation, ("project", project));

        Assert.That(
            levels, Is.EquivalentTo(new[] { "Epic|EPIC", "Story|STORY", "Task|STORY", "Bug|STORY", "Spike|STORY", "Sub-task|TASK" }));
    }

    [Test]
    public async Task Should_LeaveEpicAndSpikeOutOfCompletion_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var uncounted = await session.StringsAsync(
            "SELECT name FROM issue_type WHERE project_id = @project AND NOT counts_toward_completion", Cancellation, ("project", project));

        Assert.That(uncounted, Is.EquivalentTo(new[] { "Epic", "Spike" }));
    }
}
