using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>The Java <c>BoardCardService</c>: a board's lanes and cards, and the project's backlog.</summary>
public interface IBoardCardService
{
    /// <summary>The board's contents under <paramref name="filter"/>; null when the board is not reachable.</summary>
    Task<BoardContents?> ContentsAsync(Guid userId, Guid boardId, BoardCardFilter filter, CancellationToken cancellationToken);

    /// <summary>The backlog under <paramref name="filter"/>; null when the project is not reachable.</summary>
    Task<IReadOnlyList<BacklogRow>?> BacklogAsync(
        Guid userId, Guid projectId, BoardCardFilter filter, CancellationToken cancellationToken);
}

/// <summary>
/// The Java <c>BoardCardService.Filter</c>: an OR within a category, an AND across them. An empty or null collection does not filter.
/// </summary>
public sealed record BoardCardFilter(
    IReadOnlyList<Guid> LabelIds,
    IReadOnlyList<Guid> AssigneeIds,
    string? EpicKey,
    IssueLevel? Level,
    IReadOnlyList<Priority> Priorities,
    bool Unparented,
    Guid? ReleaseId,
    bool Unscheduled,
    bool? Blocked = null)
{
    public static BoardCardFilter None { get; } = new([], [], null, null, [], false, null, false);
}
