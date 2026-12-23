using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runs;

/// <summary><c>RunResultInput</c> as bound: <c>outcome</c> nullable, so a missing one is a field error and not a pass.</summary>
internal sealed record RunResultBody(
    RunResultOutcome? Outcome, RunSurface? Checked, string? Observed, IReadOnlyList<Guid>? DraftIds);
