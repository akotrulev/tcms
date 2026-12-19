using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>The Java <c>RankService</c>: the fractional rank of an issue among its project's.</summary>
public interface IRankService
{
    Task<TrackerGate<RankOutcome>> PlaceAsync(Guid userId, string key, RankInput input, CancellationToken cancellationToken);
}

/// <summary>The Java <c>RankService.Outcome</c>.</summary>
public abstract record RankOutcome
{
    private RankOutcome()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RankOutcome;

    public sealed record Placed(RankResult Result) : RankOutcome;

    /// <summary>Another write landed on the issue between the read and the save.</summary>
    public sealed record Stale : RankOutcome;
}
