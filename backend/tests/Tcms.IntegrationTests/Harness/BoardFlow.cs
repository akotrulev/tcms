using Tcms.Http.Contract;
using Tcms.Tracker;
using Tcms.Tracker.Boards;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One project's boards, workflow, cards and moves, driven through the services as one person (plan 030 Q2): what the Java board tests
/// did with their autowired services. Every write asserts the arm it expects.
/// </summary>
public sealed class BoardFlow(TrackerServices services, Guid userId, Guid projectId, CancellationToken cancellationToken)
{
    /// <summary>The moves from <c>New</c> to <c>Done</c>, the seeded workflow's line.</summary>
    private static readonly string[] Line =
        ["Refining", "Ready to develop", "In progress", "In review", "Ready for test", "In test", "Ready to deploy", "Done"];

    /// <summary>The seeded status that carries <c>blocking</c>, which the contract no longer reports (plan 037 C1); B2 removes it.</summary>
    private const string BlockingStatusName = "Blocked";

    public async Task<ProjectWorkflow> WorkflowAsync() =>
        await services.CallAsync<IWorkflowService, ProjectWorkflow?>(
            workflow => workflow.WorkflowAsync(userId, projectId, cancellationToken), cancellationToken)
        ?? throw new InvalidOperationException($"The workflow of project {projectId} is not reachable.");

    public async Task<IReadOnlyList<IssueStatusRef>> StatusesAsync() => (await WorkflowAsync()).Statuses;

    /// <summary>
    /// Submits the workflow with a new status called <paramref name="name"/> placed after <paramref name="neighbour"/>, or first when
    /// <paramref name="neighbour"/> is null — which is how "no neighbour" is said. It must be accepted.
    /// </summary>
    public async Task InsertStatusAsync(string name, IssueStatusKind kind, string? neighbour)
    {
        var current = await WorkflowAsync();
        var statuses = current.Statuses
            .Select(status => new SubmittedStatus(status.Id, status.Name, status.Kind, status.Position, status.Name == BlockingStatusName))
            .ToList();
        var index = neighbour is null ? 0 : statuses.FindIndex(status => status.Name == neighbour) + 1;
        statuses.Insert(index, new SubmittedStatus(null, name, kind, index, false));
        var submitted = new WorkflowSubmission(statuses, current.Types, current.Transitions);

        var gate = await services.CallAsync<IWorkflowService, TrackerGate<WorkflowOutcome>>(
            workflow => workflow.ReplaceAsync(userId, projectId, submitted, cancellationToken), cancellationToken);

        TrackerAnswers.Arm<WorkflowOutcome.Replaced, WorkflowOutcome>(gate);
    }

    public async Task<IReadOnlyList<BoardSummary>> BoardsAsync() =>
        await services.CallAsync<IBoardConfigService, IReadOnlyList<BoardSummary>?>(
            boards => boards.ListAsync(userId, projectId, cancellationToken), cancellationToken)
        ?? throw new InvalidOperationException($"The boards of project {projectId} are not reachable.");

    /// <summary>The first board of the strip — the PM board on a new project.</summary>
    public async Task<Guid> FirstBoardIdAsync() => (await BoardsAsync())[0].Id;

    public async Task<Guid> BoardIdAsync(string name) => (await BoardsAsync()).Single(board => board.Name == name).Id;

    public async Task<Board> BoardAsync(Guid boardId) =>
        await services.CallAsync<IBoardConfigService, Board?>(
            boards => boards.BoardAsync(userId, boardId, cancellationToken), cancellationToken)
        ?? throw new InvalidOperationException($"Board {boardId} is not reachable.");

    public async Task<Board> BoardNamedAsync(string name) => await BoardAsync(await BoardIdAsync(name));

    public Task<TrackerGate<BoardConfigOutcome>> CreateAsync(BoardInput input) =>
        services.CallAsync<IBoardConfigService, TrackerGate<BoardConfigOutcome>>(
            boards => boards.CreateAsync(userId, projectId, input, cancellationToken), cancellationToken);

    /// <summary>Creates a board the service must store, and answers it.</summary>
    public async Task<Board> CreatedAsync(BoardInput input) =>
        TrackerAnswers.Arm<BoardConfigOutcome.Written, BoardConfigOutcome>(await CreateAsync(input)).View;

    /// <summary>Creates <see cref="BoardInputs.Coarse"/> over the project's statuses; answers its id.</summary>
    public async Task<Guid> CoarseBoardAsync() => (await CreatedAsync(BoardInputs.Coarse(await StatusesAsync()))).Id;

    /// <summary>Creates a board of one column per status, <paramref name="limitedColumn"/> limited; answers its id.</summary>
    public async Task<Guid> PerStatusBoardAsync(
        string name, SwimlaneBy swimlaneBy = SwimlaneBy.NONE, string? limitedColumn = null, int? limit = null) =>
        (await CreatedAsync(BoardInputs.PerStatus(name, swimlaneBy, await StatusesAsync(), limitedColumn, limit))).Id;

    public Task<TrackerGate<BoardConfigOutcome>> UpdateAsync(Guid boardId, BoardInput input) =>
        services.CallAsync<IBoardConfigService, TrackerGate<BoardConfigOutcome>>(
            boards => boards.UpdateAsync(userId, boardId, input, cancellationToken), cancellationToken);

    public async Task<Board> UpdatedAsync(Guid boardId, BoardInput input) =>
        TrackerAnswers.Arm<BoardConfigOutcome.Written, BoardConfigOutcome>(await UpdateAsync(boardId, input)).View;

    public Task<TrackerGate<BoardConfigOutcome>> DeleteAsync(Guid boardId) =>
        services.CallAsync<IBoardConfigService, TrackerGate<BoardConfigOutcome>>(
            boards => boards.DeleteAsync(userId, boardId, cancellationToken), cancellationToken);

    /// <summary>Deletes a board the service must remove.</summary>
    public async Task DeletedAsync(Guid boardId) =>
        TrackerAnswers.Arm<BoardConfigOutcome.Deleted, BoardConfigOutcome>(await DeleteAsync(boardId));

    public async Task DeleteNamedAsync(string name) => await DeletedAsync(await BoardIdAsync(name));

    /// <summary>Rewrites the board without the column called <paramref name="columnName"/>, as the settings screen sends it.</summary>
    public async Task RemoveColumnAsync(string boardName, string columnName)
    {
        var board = await BoardNamedAsync(boardName);
        var kept = BoardInputs.Kept(board.Columns.Where(column => column.Name != columnName));
        await UpdatedAsync(board.Id, new BoardInput(kept, board.Name, board.SwimlaneBy));
    }

    /// <summary>The names of the board's columns that claim the status called <paramref name="statusName"/>.</summary>
    public async Task<IReadOnlyList<string>> ColumnsClaimingAsync(string boardName, string statusName) =>
        (await BoardNamedAsync(boardName)).Columns
            .Where(column => column.Statuses.Any(status => status.Name == statusName))
            .Select(column => column.Name)
            .ToList();

    public async Task<Guid> ColumnIdAsync(Guid boardId, string columnName) =>
        (await BoardAsync(boardId)).Columns.Single(column => column.Name == columnName).Id;

    public async Task<BoardCoverage> CoverageAsync() =>
        await services.CallAsync<IBoardCoverageService, BoardCoverage?>(
            coverage => coverage.CoverageOfAsync(userId, projectId, cancellationToken), cancellationToken)
        ?? throw new InvalidOperationException($"The coverage of project {projectId} is not reachable.");

    public async Task<BoardContents> ContentsAsync(Guid boardId, BoardCardFilter? filter = null) =>
        await services.CallAsync<IBoardCardService, BoardContents?>(
            cards => cards.ContentsAsync(userId, boardId, filter ?? BoardCardFilter.None, cancellationToken), cancellationToken)
        ?? throw new InvalidOperationException($"The cards of board {boardId} are not reachable.");

    /// <summary>The board's card of <paramref name="key"/>; none is the finding, named.</summary>
    public async Task<BoardIssueCard> CardAsync(Guid boardId, string key) =>
        (await ContentsAsync(boardId)).Lanes.SelectMany(lane => lane.Cards).Single(card => card.Key == key);

    public async Task<IReadOnlyList<BacklogRow>> BacklogAsync() =>
        await services.CallAsync<IBoardCardService, IReadOnlyList<BacklogRow>?>(
            cards => cards.BacklogAsync(userId, projectId, BoardCardFilter.None, cancellationToken), cancellationToken)
        ?? throw new InvalidOperationException($"The backlog of project {projectId} is not reachable.");

    public async Task<Guid> LabelAsync(string name)
    {
        var gate = await services.CallAsync<ILabelService, TrackerGate<LabelOutcome>>(
            labels => labels.CreateAsync(userId, projectId, new LabelInput("label-1", name), cancellationToken), cancellationToken);
        return TrackerAnswers.Arm<LabelOutcome.Written, LabelOutcome>(gate).View.Id;
    }

    public async Task PutLabelsAsync(string key, params Guid[] labelIds)
    {
        var gate = await services.CallAsync<ILabelService, TrackerGate<LabelOutcome>>(
            labels => labels.PutIssueLabelsAsync(userId, key, new IssueLabelsInput(labelIds), cancellationToken), cancellationToken);
        TrackerAnswers.Arm<LabelOutcome.Replaced, LabelOutcome>(gate);
    }

    public Task<TrackerGate<BoardMoveOutcome>> MoveAsync(Guid boardId, string key, Guid columnId) =>
        services.CallAsync<IBoardMoveService, TrackerGate<BoardMoveOutcome>>(
            moves => moves.MoveAsync(userId, boardId, key, columnId, cancellationToken), cancellationToken);

    /// <summary>Drops the card into the column; the drop must be accepted.</summary>
    public async Task<CardMoveResult> MovedAsync(Guid boardId, string key, Guid columnId) =>
        TrackerAnswers.Arm<BoardMoveOutcome.Moved, BoardMoveOutcome>(await MoveAsync(boardId, key, columnId)).Result;

    /// <summary>Walks the issue along the seeded line from <c>New</c> up to and including <paramref name="statusName"/>.</summary>
    public async Task WalkToAsync(string key, string statusName)
    {
        var last = Array.IndexOf(Line, statusName);
        Assert.That(last, Is.GreaterThanOrEqualTo(0), $"{statusName} is not on the seeded line");
        var statuses = await StatusesAsync();
        foreach (var step in Line.Take(last + 1))
        {
            var target = BoardInputs.StatusId(statuses, step);
            var gate = await services.CallAsync<ITransitionService, TrackerGate<TransitionOutcome>>(
                transitions => transitions.MoveAsync(userId, key, target, cancellationToken), cancellationToken);
            TrackerAnswers.Arm<TransitionOutcome.Moved, TransitionOutcome>(gate);
        }
    }
}
