using Tcms.Http.Contract;

namespace Tcms.Tracker;

/// <summary>The Java <c>TransitionService</c>: the one place an issue's status moves, and the rules that refuse a move.</summary>
public interface ITransitionService
{
    Task<TrackerGate<TransitionOutcome>> MoveAsync(
        Guid userId, string key, Guid targetStatusId, CancellationToken cancellationToken);
}

/// <summary>The Java <c>TransitionService.Outcome</c>.</summary>
public abstract record TransitionOutcome
{
    private TransitionOutcome()
    {
    }

    public sealed record UnknownStatus : TransitionOutcome;

    public sealed record NotAllowed(string From, string To) : TransitionOutcome;

    public sealed record BlockingFromDone(string From) : TransitionOutcome;

    public sealed record CloseRefused(string Detail) : TransitionOutcome;

    public sealed record Moved(Issue View) : TransitionOutcome;

    /// <summary>Another write landed on the issue between the read and the save.</summary>
    public sealed record Stale : TransitionOutcome;
}
