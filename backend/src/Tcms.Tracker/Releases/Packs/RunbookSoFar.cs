using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>What the prompt says of a part's runbook and runs before the assistant reads them (plan 045).</summary>
/// <param name="Tests">The tests of the area's runbook that a run of the release's stack takes.</param>
/// <param name="LastRun">The part's newest finished run, or null.</param>
internal sealed record RunbookSoFar(int Tests, LastRun? LastRun);

/// <summary>A finished run of a part, by number, with what it decided for each issue.</summary>
internal sealed record LastRun(int Number, IReadOnlyList<RunIssueResult> Outcomes);
