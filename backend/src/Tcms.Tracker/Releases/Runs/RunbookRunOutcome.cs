using Tcms.Http.Contract;
using RunbookRunView = Tcms.Http.Contract.RunbookRun;
using RunResultView = Tcms.Http.Contract.RunResult;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>What reading, starting or reporting to a runbook run came to (plan 045).</summary>
internal abstract record RunbookRunOutcome
{
    private RunbookRunOutcome()
    {
    }

    /// <summary>The span's outcome attribute.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record Listed(IReadOnlyList<RunSummary> Runs) : RunbookRunOutcome;

    public sealed record Read(RunbookRunView Run) : RunbookRunOutcome;

    public sealed record Started(RunbookRunView Run) : RunbookRunOutcome;

    public sealed record Reported(RunResultView Result) : RunbookRunOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RunbookRunOutcome;

    /// <summary>The release is still open.</summary>
    public sealed record NotCut : RunbookRunOutcome;

    public sealed record Frozen(string Detail) : RunbookRunOutcome;

    public sealed record AreaOwned(string Detail) : RunbookRunOutcome;

    /// <summary>The in-app or the server assistant.</summary>
    public sealed record AssistantNotAllowed : RunbookRunOutcome;

    /// <summary>Somebody else started the run.</summary>
    public sealed record NotStarter : RunbookRunOutcome;

    /// <summary>Finished or abandoned.</summary>
    public sealed record RunFinished : RunbookRunOutcome;

    public sealed record NotARunbookTest : RunbookRunOutcome;

    public sealed record NotYourDraft : RunbookRunOutcome;

    /// <summary>No such part, or no such run of this release.</summary>
    public sealed record NotFound : RunbookRunOutcome;
}
