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
public sealed class WorkflowSeedTests : OperatorVerbTest
{
    private static readonly string[] SeededStatuses =
        ["New", "Refining", "To do", "Working", "In review", "Done"];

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
    public async Task Should_HaveTheSixStatusesInOrder_When_AProjectIsSeeded()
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
            "New|NOT_STARTED", "Refining|NOT_STARTED", "To do|NOT_STARTED", "Working|IN_PROGRESS", "In review|IN_PROGRESS", "Done|DONE",
        }));
    }

    [Test]
    public async Task Should_GiveFourStatusesARole_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var roles = await session.StringsAsync(
            "SELECT name || '|' || coalesce(role, '-') FROM issue_status WHERE project_id = @project ORDER BY \"position\"",
            Cancellation, ("project", project));

        Assert.That(roles, Is.EqualTo(new[] { "New|-", "Refining|-", "To do|TO_DO", "Working|WORKING", "In review|IN_REVIEW", "Done|DONE" }));
    }

    [Test]
    public async Task Should_AllowThirtyMoves_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var moves = await session.SingleAsync<long>(
            "SELECT count(*) FROM issue_transition WHERE project_id = @project AND from_status_id <> to_status_id",
            Cancellation, ("project", project));
        var sources = await session.StringsAsync(
            """
            SELECT f.name || ':' || count(*) FROM issue_transition tr JOIN issue_status f ON f.id = tr.from_status_id
             WHERE tr.project_id = @project GROUP BY f."position", f.name ORDER BY f."position"
            """,
            Cancellation, ("project", project));

        Assert.Multiple(() =>
        {
            Assert.That(moves, Is.EqualTo(30));
            Assert.That(sources, Is.EqualTo(new[] { "New:5", "Refining:5", "To do:5", "Working:5", "In review:5", "Done:5" }));
        });
    }

    [Test]
    public async Task Should_HaveTwoBoardsClaimingAllSixStatuses_When_AProjectIsSeeded()
    {
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var boards = await session.StringsAsync(
            "SELECT name || '|' || kind FROM board WHERE project_id = @project ORDER BY \"position\", name", Cancellation, ("project", project));
        var claimed = await session.StringsAsync(
            "SELECT DISTINCT s.name FROM board_column_status bcs JOIN issue_status s ON s.id = bcs.status_id WHERE s.project_id = @project",
            Cancellation, ("project", project));
        var toDo = await session.StringsAsync(ClaimingBoardsSql, Cancellation, ("project", project), ("status", "To do"));
        var done = await session.StringsAsync(ClaimingBoardsSql, Cancellation, ("project", project), ("status", "Done"));
        var refining = await session.StringsAsync(ClaimingBoardsSql, Cancellation, ("project", project), ("status", "Refining"));

        Assert.Multiple(() =>
        {
            Assert.That(boards, Is.EqualTo(new[] { "Board|BUILDING", "Refinement|REFINEMENT" }));
            Assert.That(claimed, Is.EquivalentTo(SeededStatuses));
            Assert.That(toDo, Is.EqualTo(new[] { "Board", "Refinement" }), "To do is the hand-off between the two");
            Assert.That(done, Is.EqualTo(new[] { "Board" }));
            Assert.That(refining, Is.EqualTo(new[] { "Refinement" }));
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
