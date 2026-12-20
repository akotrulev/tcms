using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>The three entries to the one status mover: a board drop, a transition and the release page's include.</summary>
public enum Via
{
    Board,
    Transition,
    Include,
}

/// <summary>
/// One person's moves over a project's building board (plan 037 Q1): the same change of status through <c>moveBoardCard</c>,
/// <c>transitionIssue</c> and <c>includeInRelease</c>, so a test states the outcome once and names the path as a row.
/// </summary>
public sealed class BoardMoves(ApiClient api, BuildingBoard board, string token, CancellationToken cancellationToken)
{
    public BuildingBoard Board => board;

    /// <summary>A drop on the column whose default status holds <paramref name="role"/>, carrying <paramref name="stackId"/> when given.</summary>
    public Task<RestResponse> ByBoardAsync(string key, IssueStatusRole role, Guid? stackId = null) =>
        api.Boards(token).MoveRawAsync(board.Id, key, board.Column(role), stackId, cancellationToken);

    public Task<RestResponse> ByTransitionAsync(string key, IssueStatusRole role) =>
        api.Issues(token).TransitionRawAsync(key, board.Status(role), cancellationToken);

    public Task<RestResponse> ByIncludeAsync(string key) => api.Issues(token).IncludeRawAsync(key, cancellationToken);

    public Task<RestResponse> ByExcludeAsync(string key) => api.Issues(token).ExcludeRawAsync(key, cancellationToken);

    /// <summary>The move into the <c>DONE</c>-role status by <paramref name="via"/>.</summary>
    public Task<RestResponse> IntoInReleaseAsync(string key, Via via) => via switch
    {
        Via.Board => ByBoardAsync(key, IssueStatusRole.DONE),
        Via.Transition => ByTransitionAsync(key, IssueStatusRole.DONE),
        _ => ByIncludeAsync(key),
    };

    /// <summary>The card the board lists for <paramref name="key"/>, read as the same person; none is the finding.</summary>
    public async Task<BoardIssueCard> CardAsync(string key)
    {
        var contents = await api.Boards(token).CardsAsync(board.Id, cancellationToken);
        var card = contents.Lanes.SelectMany(lane => lane.Cards).SingleOrDefault(candidate => candidate.Key == key);
        Assert.That(card, Is.Not.Null, $"board {board.Id} lists no card for {key}");
        return card!;
    }
}
