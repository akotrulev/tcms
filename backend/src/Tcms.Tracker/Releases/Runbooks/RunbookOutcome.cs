using Tcms.Http.Contract;
using RunbookRevisionView = Tcms.Http.Contract.RunbookRevision;
using RunbookTestView = Tcms.Http.Contract.RunbookTest;
using RunbookView = Tcms.Http.Contract.Runbook;

namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>What reading or writing a runbook came to.</summary>
internal abstract record RunbookOutcome
{
    private RunbookOutcome()
    {
    }

    /// <summary>The span's outcome.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record Listed(IReadOnlyList<RunbookSummary> Runbooks) : RunbookOutcome;

    public sealed record Read(RunbookView Runbook) : RunbookOutcome;

    public sealed record NotesSaved(RunbookNotes Notes) : RunbookOutcome;

    public sealed record TestAdded(RunbookTestView Test) : RunbookOutcome;

    public sealed record TestSaved(RunbookTestView Test) : RunbookOutcome;

    public sealed record History(IReadOnlyList<RunbookRevisionView> Revisions) : RunbookOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RunbookOutcome;

    /// <summary>The runbook already holds as many live tests as it may.</summary>
    public sealed record Full : RunbookOutcome;

    /// <summary>The text was saved since the caller read it.</summary>
    public sealed record Changed : RunbookOutcome;

    /// <summary>No such area, or no such test in the area's runbook.</summary>
    public sealed record NotFound : RunbookOutcome;
}
