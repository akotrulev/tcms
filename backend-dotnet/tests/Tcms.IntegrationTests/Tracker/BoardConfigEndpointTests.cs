using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// <c>/projects/{projectId}/boards</c> and <c>/boards/{boardId}</c>: read by every project role, written by <c>board:configure</c>,
/// which a Test Lead does not hold. Ports the Java <c>tracker.board.BoardConfigEndpointTest</c> (plan 030 Q2).
/// </summary>
/// <remarks>One case is added: the anonymous <c>401</c>s of the board, label, card, backlog and rank operations.</remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class BoardConfigEndpointTests : BothBackendsTest
{
    private const string Unknown = "11111111-1111-4111-8111-111111111111";

    private Guid company;
    private Guid project;
    private string manager = string.Empty;
    private string lead = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "BEND", "Board Endpoint Project", Cancellation);
        var managerId = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [project], Cancellation);
        var leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.TestLead, [project], Cancellation);
        manager = await IssuedSessionAsync(managerId, company);
        lead = await IssuedSessionAsync(leadId, company);
    }

    private async Task<BoardInput> StakeholderBoardAsync() =>
        BoardInputs.Coarse(
            await TrackerRows.StatusesAsync(company, project, Cancellation), "Stakeholder board", SwimlaneBy.ASSIGNEE, 4);

    private Task<Guid> BoardIdAsync(string name) => TrackerRows.BoardIdAsync(company, project, name, Cancellation);

    [Test]
    public async Task Should_ServeThreeBoardsInStripOrder_When_AProjectIsNew()
    {
        var boards = await Api.Boards(manager).ListAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(boards.Select(board => board.Name), Is.EqualTo(new[] { "PM board", "Dev board", "QA board" }));
            Assert.That(boards.Select(board => board.ColumnCount).First(), Is.EqualTo(6));
            Assert.That(boards.Select(board => board.StatusCount).First(), Is.EqualTo(6), "a board claims a subset");
            Assert.That(boards.Select(board => board.StatusCount).Last(), Is.EqualTo(5));
            Assert.That(boards.Select(board => board.SwimlaneBy).First(), Is.EqualTo(SwimlaneBy.EPIC));
        });
    }

    [Test]
    public async Task Should_ServeColumnsInPositionOrder_When_ABoardIsRead()
    {
        var board = await Api.Boards(manager).GetAsync(await BoardIdAsync("PM board"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                board.Columns.Select(column => column.Name),
                Is.EqualTo(new[] { "New", "Refining", "Ready to develop", "Ready to deploy", "Done", "Blocked" }));
            Assert.That(board.Columns.Select(column => column.Position), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }));
            Assert.That(board.Columns.Select(column => column.Statuses.Count), Has.All.GreaterThan(0));
            Assert.That(
                board.Columns.Select(column => column.DefaultStatusId),
                Is.EqualTo(board.Columns.Select(column => column.Statuses.Select(status => status.Id).FirstOrDefault())),
                "the default is one of the statuses the column claims");
            Assert.That(board.ProjectId, Is.EqualTo(project));
        });
    }

    [Test]
    public async Task Should_LetATestLeadReadAndNotConfigure_When_TheyAskForBoards()
    {
        var listed = await Api.Boards(lead).ListRawAsync(project, Cancellation);
        var read = await Api.Boards(lead).GetRawAsync(await BoardIdAsync("PM board"), Cancellation);

        var created = await Api.Boards(lead).CreateRawAsync(project, await StakeholderBoardAsync(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.OK), listed.Content);
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), read.Content);
            Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), created.Content);
        });
    }

    [Test]
    public async Task Should_AddItLastInTheStrip_When_AFourthBoardIsCreated()
    {
        var created = await Api.Boards(manager).CreateAsync(project, await StakeholderBoardAsync(), Cancellation);

        var boards = await Api.Boards(manager).ListAsync(project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(created.Name, Is.EqualTo("Stakeholder board"));
            Assert.That(created.Columns, Has.Count.EqualTo(3));
            Assert.That(created.Columns.Skip(1).First().Statuses, Has.Count.EqualTo(7));
            Assert.That(
                boards.Select(board => board.Name),
                Is.EqualTo(new[] { "PM board", "Dev board", "QA board", "Stakeholder board" }));
        });
    }

    [Test]
    public async Task Should_StoreTheBoard_When_ItLeavesStatusesUnclaimed()
    {
        var statuses = await TrackerRows.StatusesAsync(company, project, Cancellation);
        var half = new BoardInput(
            [BoardInputs.Column("Everything else", statuses, null, "New")], "Half a board", SwimlaneBy.NONE);

        var stored = await Api.Boards(manager).CreateAsync(project, half, Cancellation);

        Assert.That(stored.Columns, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Should_NameTheBoardsShowingEachStatus_When_CoverageIsRead()
    {
        var coverage = await Api.Boards(manager).CoverageAsync(project, Cancellation);

        var readyForTest = coverage.Rows.Single(row => row.Status.Name == "Ready for test");
        Assert.Multiple(() =>
        {
            Assert.That(coverage.Rows, Has.Count.EqualTo(11));
            Assert.That(coverage.Uncovered, Is.Empty);
            Assert.That(readyForTest.Claims.Select(claim => claim.BoardName), Is.EqualTo(new[] { "Dev board", "QA board" }));
            Assert.That(readyForTest.Claims.Select(claim => claim.ColumnName).First(), Is.EqualTo("Ready for test"));
        });
    }

    [Test]
    public async Task Should_ServeCoverage_When_ATestLeadAsks()
    {
        var response = await Api.Boards(lead).CoverageRawAsync(project, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Should_RefuseTheLastBoardAndDeleteTheOthers_When_BoardsAreDeleted()
    {
        var boards = Api.Boards(manager);
        var pm = await BoardIdAsync("PM board");

        var qa = await boards.DeleteRawAsync(await BoardIdAsync("QA board"), Cancellation);
        var dev = await boards.DeleteRawAsync(await BoardIdAsync("Dev board"), Cancellation);
        var last = await boards.DeleteRawAsync(pm, Cancellation);
        var extra = (await boards.CreateAsync(project, await StakeholderBoardAsync(), Cancellation)).Id;
        var deleted = await boards.DeleteRawAsync(extra, Cancellation);
        var gone = await boards.GetRawAsync(extra, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(qa.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), qa.Content);
            Assert.That(dev.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), dev.Content);
            Assert.That(last.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), last.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), gone.Content);
        });
    }

    [Test]
    public async Task Should_Answer404_When_TheBoardIsNotTheCallers()
    {
        var read = await Api.Boards(manager).GetRawAsync(Ids.NewId(), Cancellation);
        var written = await Api.Boards(manager).UpdateRawAsync(Ids.NewId(), await StakeholderBoardAsync(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
            Assert.That(written.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), written.Content);
        });
    }

    [TestCase(Method.Get, "/api/v1/projects/" + Unknown + "/boards")]
    [TestCase(Method.Post, "/api/v1/projects/" + Unknown + "/boards")]
    [TestCase(Method.Get, "/api/v1/boards/" + Unknown)]
    [TestCase(Method.Patch, "/api/v1/boards/" + Unknown)]
    [TestCase(Method.Delete, "/api/v1/boards/" + Unknown)]
    [TestCase(Method.Get, "/api/v1/projects/" + Unknown + "/boards/coverage")]
    [TestCase(Method.Get, "/api/v1/projects/" + Unknown + "/labels")]
    [TestCase(Method.Post, "/api/v1/projects/" + Unknown + "/labels")]
    [TestCase(Method.Patch, "/api/v1/labels/" + Unknown)]
    [TestCase(Method.Delete, "/api/v1/labels/" + Unknown)]
    [TestCase(Method.Put, "/api/v1/issues/BEND-1/labels")]
    [TestCase(Method.Get, "/api/v1/boards/" + Unknown + "/cards")]
    [TestCase(Method.Post, "/api/v1/boards/" + Unknown + "/cards/BEND-1/move")]
    [TestCase(Method.Get, "/api/v1/projects/" + Unknown + "/backlog")]
    [TestCase(Method.Put, "/api/v1/issues/BEND-1/rank")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(method, path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
