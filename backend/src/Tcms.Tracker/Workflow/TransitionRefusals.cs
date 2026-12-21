using Tcms.Http;

namespace Tcms.Tracker.Workflow;

/// <summary>The sentences a refused move answers with, on the issue's page and on a board alike. All 409s.</summary>
internal static class TransitionRefusals
{
    /// <param name="legal">Where the workflow does let the issue go from <paramref name="from"/>; named when there is any.</param>
    public static ProblemResult NotAllowed(string from, string to, IReadOnlyList<string>? legal = null) =>
        ProblemResults.Conflict(
            "That move isn't allowed",
            $"This project's workflow does not allow an issue to go from {from} to {to}. Someone who can edit the workflow can "
            + "add that step."
            + (legal is { Count: > 0 } ? $" From {from} it can go to {string.Join(", ", legal)}." : string.Empty));

    /// <summary>409, not 403: the caller holds <c>issue:write</c>, and the project's policy refuses the move.</summary>
    public static ProblemResult CloseRefused(string detail) => ProblemResults.Conflict("This one needs a second person", detail);
}
