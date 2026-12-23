using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>A result ready to be stored.</summary>
internal sealed record RunResultContent(
    RunResultOutcome Outcome, RunSurface? Checked, string Observed, IReadOnlyList<Guid> DraftIds);
