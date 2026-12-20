using Tcms.Http.Contract;

namespace Tcms.Tracker;

/// <summary>The Java <c>TransitionService</c>: the one place an issue's status moves, and the rules that refuse a move.</summary>
public interface ITransitionService
{
    Task<TrackerGate<TransitionOutcome>> MoveAsync(
        Guid userId, string key, Guid targetStatusId, CancellationToken cancellationToken);

    /// <summary>
    /// The move of a card dropped on a board. <paramref name="stackId"/> names the stack of an issue that has none and is used only
    /// when the move enters the <c>DONE</c> role; null says nothing.
    /// </summary>
    Task<TrackerGate<TransitionOutcome>> MoveAsync(
        Guid userId, string key, Guid targetStatusId, Guid? stackId, CancellationToken cancellationToken);
}

/// <summary>The Java <c>TransitionService.Outcome</c>.</summary>
public abstract record TransitionOutcome
{
    private TransitionOutcome()
    {
    }

    public sealed record UnknownStatus : TransitionOutcome;

    /// <param name="Legal">The names of the statuses the workflow does let the issue go to from <paramref name="From"/>, in workflow order; null when not asked.</param>
    public sealed record NotAllowed(string From, string To, IReadOnlyList<string>? Legal = null) : TransitionOutcome;

    public sealed record CloseRefused(string Detail) : TransitionOutcome;

    public sealed record Moved(Issue View) : TransitionOutcome;

    /// <summary>A <c>stackId</c> that is none of the project's stacks.</summary>
    public sealed record UnknownStack : TransitionOutcome;

    /// <summary>A <c>stackId</c> the release rules refuse: another stack than the issue's, or an archived one.</summary>
    public sealed record PlacementRefused(string Type, string Detail) : TransitionOutcome;

    /// <summary>Another write landed on the issue between the read and the save.</summary>
    public sealed record Stale : TransitionOutcome;
}
