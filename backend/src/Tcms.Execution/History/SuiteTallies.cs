using Tcms.Execution.Statistics;
using Tcms.Http.Contract;

namespace Tcms.Execution.History;

internal static class SuiteTallies
{
    public static SuiteTally Of(SuiteRunRow row) =>
        new(
            new ResultCounts(
                row.Blocked,
                row.Failed,
                row.NotRun,
                row.Passed,
                row.Skipped,
                row.Passed + row.Failed + row.Blocked + row.Skipped + row.NotRun),
            Instant.Of(row.LastExecutedAt),
            row.SuiteVersionNo);

    /// <summary>The age of the stalest rollup row on the page, or null when every entry was computed live.</summary>
    public static DateTimeOffset? ComputedAt(IReadOnlyList<SuiteRunRow> summaries) =>
        summaries.Count == 0 ? null : Instant.Of(summaries.Min(row => row.UpdatedAt));

    /// <summary>
    /// The newest version authored at or before <paramref name="moment"/>, the higher number breaking a tie, and 1 (every suite's
    /// starting number) when none was. Every mark is examined: authoring order need not follow version order.
    /// </summary>
    public static int VersionAt(IReadOnlyList<VersionMark> marks, DateTimeOffset moment) =>
        marks.Where(mark => mark.OccurredAt <= moment)
            .OrderByDescending(mark => mark.OccurredAt)
            .ThenByDescending(mark => mark.VersionNo)
            .Select(mark => (int?)mark.VersionNo)
            .FirstOrDefault() ?? 1;
}
