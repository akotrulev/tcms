using Tcms.Http.Contract;
using RunbookRunView = Tcms.Http.Contract.RunbookRun;
using RunAssumptionView = Tcms.Http.Contract.RunAssumption;
using RunResultView = Tcms.Http.Contract.RunResult;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>What reading, starting, reporting to or finishing a runbook run, or confirming its assumption, came to (plan 045).</summary>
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

    public sealed record Finished(RunbookRunView Run) : RunbookRunOutcome;

    public sealed record Confirmed(RunAssumptionView Assumption) : RunbookRunOutcome;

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

    /// <summary>An issue named at finish is not counted in the run's part.</summary>
    public sealed record NotAReleaseIssue : RunbookRunOutcome;

    /// <summary>An API token asked to confirm an assumption.</summary>
    public sealed record PersonRequired : RunbookRunOutcome;

    /// <summary>Another write landed on an issue while the run was being finished.</summary>
    public sealed record Stale : RunbookRunOutcome;

    /// <summary>No such part, or no such run or assumption of this release.</summary>
    public sealed record NotFound : RunbookRunOutcome;
}
