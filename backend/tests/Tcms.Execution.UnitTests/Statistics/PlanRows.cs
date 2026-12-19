using Tcms.Execution.Statistics;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests.Statistics;

/// <summary>Builds the rows the plan arithmetic reads: ids are small numbers, instants are days after 1 June 2026.</summary>
internal static class PlanRows
{
    public static readonly DateTimeOffset Epoch = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    public static DateTimeOffset Day(int days) => Epoch.AddDays(days);

    public static PlanRow Row(
        int execution, int @case, StatusKind kind, int? day = null, int run = 1, int configuration = 1, int? runStarted = null) =>
        new(
            TestIds.Of(execution),
            TestIds.Of(@case),
            kind,
            day is { } executed ? Day(executed) : null,
            TestIds.Of(run),
            $"TR-{run}",
            TestIds.Of(configuration),
            runStarted is { } started ? Day(started) : null);

    public static ScopedCase Scoped(int @case, int? suite = null) =>
        new(
            TestIds.Of(@case),
            $"TC-{@case}",
            @case,
            $"Case {@case}",
            suite is { } id ? TestIds.Of(id) : null,
            suite is { } key ? $"TS-{key}" : null,
            suite is { } name ? $"Suite {name}" : null);
}
