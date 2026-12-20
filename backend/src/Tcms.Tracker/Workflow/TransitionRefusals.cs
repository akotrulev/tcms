using Tcms.Http;

namespace Tcms.Tracker.Workflow;

/// <summary>The sentences a refused move answers with, on the issue's page and on a board alike. All 409s.</summary>
internal static class TransitionRefusals
{
    public static ProblemResult NotAllowed(string from, string to) =>
        ProblemResults.Conflict(
            "That move isn't allowed",
            $"This project's workflow does not allow an issue to go from {from} to {to}. Someone who can edit the workflow can "
            + "add that step.");

    /// <summary>It does not offer to edit the workflow: adding the pair would not make this legal.</summary>
    public static ProblemResult BlockingFromDone(string from) =>
        ProblemResults.Conflict(
            "Finished work cannot be blocked",
            $"This issue is in {from}, which is a done status, and Blocked is where work waits. Move it back into the flow first "
            + "if it needs more work.");

    /// <summary>409, not 403: the caller holds <c>issue:write</c>, and the project's policy refuses the move.</summary>
    public static ProblemResult CloseRefused(string detail) => ProblemResults.Conflict("This one needs a second person", detail);
}
