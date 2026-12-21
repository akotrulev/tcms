using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC15 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>: a Manager owns the names and columns, not the roles
/// (TP-145–TP-147, TP-150, TP-152; TP-149 reads `openReleases` and a card's group, so it is in `BoardListingTests`). TP-148 and TP-151 are the existing <c>WorkflowEndpointTests</c> and <c>BoardConfigEndpointTests</c>.
/// Red on the old seed, which has no role to keep; the refusals are red until B3.
/// </summary>
[TestFixture]
public sealed class ColumnConfigTests : BoardTest
{
    [TestCase(IssueStatusRole.TO_DO, "Backlog ready")]
    [TestCase(IssueStatusRole.WORKING, "In progress")]
    [TestCase(IssueStatusRole.IN_REVIEW, "Reviewing")]
    [TestCase(IssueStatusRole.DONE, "Shipped")]
    [Category("AC15"), Category("TP-145"), Category("TC-BRD-090")]
    public async Task Should_KeepTheIdTheIssuesAndTheRole_When_AManagerRenamesAStatus(IssueStatusRole role, string name)
    {
        var statusId = await Stage.StatusAsync(World.Yard, role);
        var key = await Stage.CardAsync(World.Yard, role, "Stays put");
        var before = await Stage.WorkflowAsync(World.Yard);

        var saved = await Stage.SaveWorkflowAsync(World.Yard, before.WithStatusNamed(statusId, name));

        var renamed = saved.Statuses.Single(status => status.Id == statusId);
        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(renamed.Name, Is.EqualTo(name), "name");
            Assert.That(renamed.Role, Is.EqualTo(role), "role");
            Assert.That(marks.StatusId, Is.EqualTo(statusId), $"the issue stays in the status named {name}");
        });
    }

    [TestCase(IssueStatusRole.TO_DO, IssueStatusRole.WORKING)]
    [TestCase(IssueStatusRole.WORKING, IssueStatusRole.TO_DO)]
    [TestCase(IssueStatusRole.IN_REVIEW, IssueStatusRole.WORKING)]
    [TestCase(IssueStatusRole.DONE, IssueStatusRole.IN_REVIEW)]
    [Category("AC15"), Category("TP-146"), Category("TC-BRD-091")]
    public async Task Should_Refuse422StatusHasRoleAndRemoveNothing_When_AStatusWithARoleIsDeleted(IssueStatusRole role, IssueStatusRole reassignTo)
    {
        var statusId = await Stage.StatusAsync(World.Yard, role);
        var target = await Stage.StatusAsync(World.Yard, reassignTo);

        var response = await ManagerWorkflows.RemoveStatusRawAsync(World.Yard.Id, statusId, target, Cancellation);

        var after = await Stage.WorkflowAsync(World.Yard);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), $"{role}: {response.Content}");
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("status-has-role"), $"{role}");
            Assert.That(after.Statuses.Select(status => status.Id), Does.Contain(statusId), $"{role} is still in the workflow");
        });
    }

    [TestCase(IssueStatusRole.TO_DO)]
    [TestCase(IssueStatusRole.WORKING)]
    [TestCase(IssueStatusRole.IN_REVIEW)]
    [TestCase(IssueStatusRole.DONE)]
    [Category("AC15"), Category("TP-146"), Category("TC-BRD-091")]
    public async Task Should_Refuse422StatusHasRoleAndRemoveNothing_When_APutOmitsAStatusWithARole(IssueStatusRole role)
    {
        var statusId = await Stage.StatusAsync(World.Yard, role);
        var before = await Stage.WorkflowAsync(World.Yard);

        var response = await ManagerWorkflows.PutRawAsync(World.Yard.Id, before.WithoutStatusId(statusId), Cancellation);

        var after = await Stage.WorkflowAsync(World.Yard);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), $"{role}: {response.Content}");
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("status-has-role"), $"{role}");
            Assert.That(after.Statuses.Select(status => status.Id), Does.Contain(statusId), $"{role} is still in the workflow");
        });
    }

    [Test, Category("AC15"), Category("TP-147"), Category("TC-BRD-092")]
    public async Task Should_Refuse400AndKeepTheRole_When_APutChangesAStatusesRole()
    {
        var statusId = await Stage.StatusAsync(World.Yard, IssueStatusRole.TO_DO);
        var before = await Stage.WorkflowAsync(World.Yard);

        var response = await ManagerWorkflows.PutRawAsync(World.Yard.Id, before.WithRole(statusId, IssueStatusRole.WORKING), Cancellation);

        var after = await Stage.WorkflowAsync(World.Yard);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(after.Statuses.Single(status => status.Id == statusId).Role, Is.EqualTo(IssueStatusRole.TO_DO), "role");
        });
    }

    [Test, Category("AC15"), Category("TP-147"), Category("TC-BRD-092")]
    public async Task Should_Refuse400AndKeepTheRole_When_APutDropsAStatusesRole()
    {
        var statusId = await Stage.StatusAsync(World.Yard, IssueStatusRole.WORKING);
        var before = await Stage.WorkflowAsync(World.Yard);

        var response = await ManagerWorkflows.PutRawAsync(World.Yard.Id, before.WithRole(statusId, null), Cancellation);

        var after = await Stage.WorkflowAsync(World.Yard);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(after.Statuses.Single(status => status.Id == statusId).Role, Is.EqualTo(IssueStatusRole.WORKING), "role");
        });
    }

    [Test, Category("AC15"), Category("TP-150"), Category("TC-BRD-094")]
    public async Task Should_SaveAndReadBackAnAddedColumn_When_AManagerAddsOne()
    {
        var wontDo = await Stage.AddWontDoAsync(World.Yard);
        var building = await Stage.BuildingAsync(World.Yard);
        var board = await ManagerBoards.GetAsync(building.Id, Cancellation);
        var input = board.AsInput();
        // Saving Won't do already put it on its neighbour's column (plan 037 D21); the new column takes it over, one status one column.
        var unclaimed = input.Columns.Select(column => column with { StatusIds = [.. column.StatusIds.Where(id => id != wontDo)] });
        var added = input with { Columns = [.. unclaimed, new BoardColumnInput(wontDo, null, "Dropped", [wontDo], null)] };

        await ManagerBoards.UpdateAsync(board.Id, added, Cancellation);

        var read = await ManagerBoards.GetAsync(board.Id, Cancellation);
        Assert.That(
            read.Columns.OrderBy(column => column.Position).Select(column => column.Name),
            Is.EqualTo(new[] { "To do", "Working", "In review", "In release", "Dropped" }));
    }

    [Test, Category("AC15"), Category("TP-150"), Category("TC-BRD-094")]
    public async Task Should_SaveAndReadBackARemovedColumn_When_AManagerRemovesOne()
    {
        var building = await Stage.BuildingAsync(World.Yard);
        var board = await ManagerBoards.GetAsync(building.Id, Cancellation);

        await ManagerBoards.UpdateAsync(board.Id, board.AsInput().WithoutColumn(building.Column(IssueStatusRole.IN_REVIEW)), Cancellation);

        var read = await ManagerBoards.GetAsync(board.Id, Cancellation);
        Assert.That(
            read.Columns.OrderBy(column => column.Position).Select(column => column.Name),
            Is.EqualTo(new[] { "To do", "Working", "In release" }));
    }

    [Test, Category("AC15"), Category("TP-150"), Category("TC-BRD-094")]
    public async Task Should_SaveAndReadBackTheNewOrder_When_AManagerReordersTheColumns()
    {
        var building = await Stage.BuildingAsync(World.Yard);
        var board = await ManagerBoards.GetAsync(building.Id, Cancellation);
        var reordered = board.AsInput().Reordered(
            building.Column(IssueStatusRole.WORKING),
            building.Column(IssueStatusRole.TO_DO),
            building.Column(IssueStatusRole.IN_REVIEW),
            building.Column(IssueStatusRole.DONE));

        await ManagerBoards.UpdateAsync(board.Id, reordered, Cancellation);

        var read = await ManagerBoards.GetAsync(board.Id, Cancellation);
        Assert.That(
            read.Columns.OrderBy(column => column.Position).Select(column => column.Name),
            Is.EqualTo(new[] { "Working", "To do", "In review", "In release" }));
    }

    [Test, Category("AC15"), Category("TP-150"), Category("TC-BRD-094")]
    public async Task Should_SaveAndReadBackAWipLimitAndSwimlanes_When_AManagerSetsThem()
    {
        var building = await Stage.BuildingAsync(World.Yard);
        var board = await ManagerBoards.GetAsync(building.Id, Cancellation);
        var edited = board.AsInput().WithWipLimit(building.Column(IssueStatusRole.WORKING), 3).WithSwimlanes(SwimlaneBy.EPIC);

        await ManagerBoards.UpdateAsync(board.Id, edited, Cancellation);

        var read = await ManagerBoards.GetAsync(board.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(read.Columns.Single(column => column.Id == building.Column(IssueStatusRole.WORKING)).WipLimit, Is.EqualTo(3), "WIP limit");
            Assert.That(read.SwimlaneBy, Is.EqualTo(SwimlaneBy.EPIC), "swimlanes");
        });
    }

    [Test, Category("AC15"), Category("AC4"), Category("TP-152"), Category("TC-BRD-095")]
    public async Task Should_BeBuilding_When_AManagerCreatesABoard()
    {
        var toDo = await Stage.StatusAsync(World.Yard, IssueStatusRole.TO_DO);
        var input = new BoardInput([new BoardColumnInput(toDo, null, "Only column", [toDo], null)], "Mine", SwimlaneBy.NONE);

        var created = await ManagerBoards.CreateAsync(World.Yard.Id, input, Cancellation);

        Assert.That(created.Kind, Is.EqualTo(BoardKind.BUILDING));
    }

    [Test, Category("AC15"), Category("AC4"), Category("TP-152"), Category("TC-BRD-095")]
    public async Task Should_KeepTheKind_When_AManagerUpdatesTheRefinementBoard()
    {
        var refinement = await Stage.RefinementAsync(World.Yard);

        var updated = await ManagerBoards.UpdateAsync(refinement.Id, refinement.AsInput().WithSwimlanes(SwimlaneBy.ASSIGNEE), Cancellation);

        var read = await ManagerBoards.GetAsync(refinement.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(updated.Kind, Is.EqualTo(BoardKind.REFINEMENT), "the update's answer");
            Assert.That(read.Kind, Is.EqualTo(BoardKind.REFINEMENT), "read back");
        });
    }
}
