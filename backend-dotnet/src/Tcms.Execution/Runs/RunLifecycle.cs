using Tcms.Execution.Persistence;

namespace Tcms.Execution.Runs;

/// <summary>
/// Which run moves are legal — the Java <c>RunLifecycle</c>. Closed is completed or aborted. Reopening derives its target from
/// whether the run ever started, so an untouched aborted run cannot come back claiming to have run.
/// </summary>
internal static class RunLifecycle
{
    internal abstract record Decision
    {
        internal sealed record Move(string Target) : Decision;

        /// <summary>Already there: agreement, not a conflict. Nothing is stamped and nothing audited.</summary>
        internal sealed record Unchanged : Decision;

        internal sealed record Refused(string Message) : Decision;
    }

    /// <summary>Why a write to a closed run's results is refused.</summary>
    public const string ClosedMessage =
        "This run has ended, so its results and evidence can no longer change. Reopen the run to make changes.";

    /// <summary>The status named, or null for anything that is not one.</summary>
    public static string? Parse(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        RunStatus.NotStarted => RunStatus.NotStarted,
        RunStatus.InProgress => RunStatus.InProgress,
        RunStatus.Completed => RunStatus.Completed,
        RunStatus.Aborted => RunStatus.Aborted,
        _ => null,
    };

    public static bool IsClosed(string status) => status is RunStatus.Completed or RunStatus.Aborted;

    public static Decision Decide(string current, string requested, bool hasStarted)
    {
        var target = IsClosed(requested) ? requested : hasStarted ? RunStatus.InProgress : RunStatus.NotStarted;
        if (target == current)
        {
            return new Decision.Unchanged();
        }

        if (IsClosed(current) && IsClosed(target))
        {
            return new Decision.Refused("This run has already ended. Reopen it before recording a different outcome.");
        }

        return target == RunStatus.Completed && current == RunStatus.NotStarted
            ? new Decision.Refused("Nothing has been recorded in this run yet, so it cannot be completed. Abort it instead.")
            : new Decision.Move(target);
    }

    /// <summary>The audit action, by where the run landed.</summary>
    public static string ActionFor(string target) => target switch
    {
        RunStatus.Completed => "run.closed",
        RunStatus.Aborted => "run.aborted",
        _ => "run.reopened",
    };
}
