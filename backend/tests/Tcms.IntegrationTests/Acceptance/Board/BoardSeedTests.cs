using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC1 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>: what a new project starts with — two boards, six statuses with
/// roles, every move allowed, the types that start on the refinement board (TP-008–TP-011). Red until B2 on the old seed: eleven
/// statuses, three boards, no role. These are the only tests that name a status; every other test finds it by role.
/// </summary>
[TestFixture]
public sealed class BoardSeedTests : BoardTest
{
    [Test, Category("AC1"), Category("TP-008"), Category("TC-BRD-013")]
    public async Task Should_ListBoardThenRefinement_When_TheProjectIsNew()
    {
        var boards = await ManagerBoards.ListAsync(World.Yard.Id, Cancellation);

        Assert.That(boards.Select(board => (board.Name, board.Kind)), Is.EqualTo(new[]
        {
            ("Board", BoardKind.BUILDING),
            ("Refinement", BoardKind.REFINEMENT),
        }));
    }

    [Test, Category("AC1"), Category("TP-008"), Category("TC-BRD-013")]
    public async Task Should_ClaimToDoWorkingInReviewAndDone_When_TheBuildingBoardIsNew()
    {
        var boards = await ManagerBoards.ListAsync(World.Yard.Id, Cancellation);

        var board = await ManagerBoards.GetAsync(boards.Single(candidate => candidate.Name == "Board").Id, Cancellation);

        Assert.That(
            board.Columns.OrderBy(column => column.Position).Select(column => (column.Name, string.Join(',', column.Statuses.Select(status => status.Name)))),
            Is.EqualTo(new[]
            {
                ("To do", "To do"),
                ("Working", "Working"),
                ("In review", "In review"),
                ("In release", "Done"),
            }));
    }

    [Test, Category("AC1"), Category("TP-008"), Category("TC-BRD-013")]
    public async Task Should_ClaimNewRefiningAndToDo_When_TheRefinementBoardIsNew()
    {
        var boards = await ManagerBoards.ListAsync(World.Yard.Id, Cancellation);

        var board = await ManagerBoards.GetAsync(boards.Single(candidate => candidate.Name == "Refinement").Id, Cancellation);

        Assert.That(
            board.Columns.OrderBy(column => column.Position).Select(column => (column.Name, string.Join(',', column.Statuses.Select(status => status.Name)))),
            Is.EqualTo(new[]
            {
                ("New", "New"),
                ("Refining", "Refining"),
                ("Ready", "To do"),
            }));
    }

    [Test, Category("AC1"), Category("TP-009"), Category("TC-BRD-013")]
    public async Task Should_HaveSixStatusesWithKindsAndRoles_When_TheProjectIsNew()
    {
        var workflow = await ManagerWorkflows.GetAsync(World.Yard.Id, Cancellation);

        Assert.That(
            workflow.Statuses.OrderBy(status => status.Position).Select(status => (status.Name, status.Kind, status.Role)),
            Is.EqualTo(new (string, IssueStatusKind, IssueStatusRole?)[]
            {
                ("New", IssueStatusKind.NOT_STARTED, null),
                ("Refining", IssueStatusKind.NOT_STARTED, null),
                ("To do", IssueStatusKind.NOT_STARTED, IssueStatusRole.TO_DO),
                ("Working", IssueStatusKind.IN_PROGRESS, IssueStatusRole.WORKING),
                ("In review", IssueStatusKind.IN_PROGRESS, IssueStatusRole.IN_REVIEW),
                ("Done", IssueStatusKind.DONE, IssueStatusRole.DONE),
            }));
    }

    [Test, Category("AC1"), Category("TP-009"), Category("TC-BRD-013")]
    public async Task Should_HaveNoPmDevOrQaBoard_When_TheProjectIsNew()
    {
        var boards = await ManagerBoards.ListAsync(World.Yard.Id, Cancellation);

        Assert.That(boards.Select(board => board.Name), Does.Not.Contain("PM board").And.Not.Contain("Dev board").And.Not.Contain("QA board"));
    }

    [Test, Category("AC1"), Category("TP-010"), Category("TC-BRD-014")]
    public async Task Should_AllowEveryMoveBetweenTwoDifferentStatuses_When_TheProjectIsNew()
    {
        var workflow = await ManagerWorkflows.GetAsync(World.Yard.Id, Cancellation);

        var perSource = workflow.Transitions.GroupBy(move => move.FromStatusId).Select(group => group.Select(move => move.ToStatusId).Distinct().Count()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(workflow.Transitions.Select(move => (move.FromStatusId, move.ToStatusId)).Distinct().Count(), Is.EqualTo(30), "distinct moves (6 × 5)");
            Assert.That(workflow.Transitions.Where(move => move.FromStatusId == move.ToStatusId), Is.Empty, "no move onto itself");
            Assert.That(perSource, Is.EqualTo(new[] { 5, 5, 5, 5, 5, 5 }), "each of the six statuses reaches the other five");
        });
    }

    [Test, Category("AC1"), Category("AC3"), Category("TP-011"), Category("TC-BRD-013")]
    public async Task Should_FlagEpicAndStoryOnly_When_TheProjectIsNew()
    {
        var flagged = await BoardRows.NeedsRefinementTypesAsync(World.Company, World.Yard.Id, Cancellation);

        Assert.That(flagged, Is.EqualTo(new[] { "Epic", "Story" }));
    }
}
