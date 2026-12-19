using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>The Java <c>BoardConfigService</c>: a project's boards, their columns and the statuses each column claims.</summary>
public interface IBoardConfigService
{
    /// <summary>The project's boards in strip order; null when the project is not reachable.</summary>
    Task<IReadOnlyList<BoardSummary>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);

    /// <summary>One board's configuration; null when it is not reachable.</summary>
    Task<Board?> BoardAsync(Guid userId, Guid boardId, CancellationToken cancellationToken);

    Task<TrackerGate<BoardConfigOutcome>> CreateAsync(
        Guid userId, Guid projectId, BoardInput input, CancellationToken cancellationToken);

    Task<TrackerGate<BoardConfigOutcome>> UpdateAsync(
        Guid userId, Guid boardId, BoardInput input, CancellationToken cancellationToken);

    Task<TrackerGate<BoardConfigOutcome>> DeleteAsync(Guid userId, Guid boardId, CancellationToken cancellationToken);
}

/// <summary>The Java <c>BoardConfigService.Outcome</c>.</summary>
public abstract record BoardConfigOutcome
{
    private BoardConfigOutcome()
    {
    }

    public sealed record Unprocessable(string Title, string Detail) : BoardConfigOutcome;

    public sealed record Written(Board View) : BoardConfigOutcome;

    public sealed record Deleted : BoardConfigOutcome;

    /// <summary>Another writer saved this board first: a 409.</summary>
    public sealed record Stale : BoardConfigOutcome;
}
