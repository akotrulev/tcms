using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>A runbook test's newest result in a release, and the run that reported it.</summary>
internal sealed record LatestTestResult(RunResultOutcome Outcome, Guid RunId, int RunNumber);
