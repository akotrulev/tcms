using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>One finished run's report on one issue, with the run that made it.</summary>
/// <param name="Checked">What the outcome looked at; null for <c>NOT_TESTED</c>.</param>
internal sealed record RunReport(Guid RunId, int Number, CheckedSurface? Checked, ReportedRun Reported);
