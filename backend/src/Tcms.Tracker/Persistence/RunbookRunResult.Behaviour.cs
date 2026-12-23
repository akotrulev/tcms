using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>One result per test of a run, replaced by each report while the run is running.</summary>
public sealed partial class RunbookRunResult
{
    /// <summary>The row of a test's first report, which <see cref="Report"/> then fills.</summary>
    internal static RunbookRunResult Of(Guid id, Guid companyId, Guid runId, Guid testId) =>
        new() { Id = id, CompanyId = companyId, RunId = runId, TestId = testId };

    /// <param name="revisionId">The text of the test as it is now, the one that was run.</param>
    /// <param name="surface">What was looked at; null for a test that was not run.</param>
    internal void Report(
        Guid revisionId, RunResultOutcome outcome, RunSurface? surface, string observed, DateTimeOffset now)
    {
        RevisionId = revisionId;
        Outcome = outcome.ToString();
        Checked = surface?.ToString();
        Observed = observed;
        RecordedAt = now.UtcDateTime;
    }
}
