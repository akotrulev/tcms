using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>The Java <c>BoardCoverageService</c>: which boards show each status, and which statuses none of them do.</summary>
public interface IBoardCoverageService
{
    /// <summary>The project's matrix; null when the project is not reachable.</summary>
    Task<BoardCoverage?> CoverageOfAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);
}
