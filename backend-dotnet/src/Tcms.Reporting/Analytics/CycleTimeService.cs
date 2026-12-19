using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.Reporting.Analytics;

/// <summary>
/// How long issues take to finish, per type and never as one aggregate — the Java <c>CycleTimeService</c>. Measured from
/// creation, and the answer says so: nothing records when work on an issue started.
/// </summary>
internal sealed class CycleTimeService(ProjectScope scope, ICompanyContext company, IDeliveryFacts facts, TimeProvider time)
{
    /// <summary>Below this many completions in the whole window, a median is a coincidence.</summary>
    private const int Enough = 5;

    public async Task<AnalyticsRead<CycleTimeReport>> OfAsync(
        Guid userId, Guid projectId, int windowDays, CancellationToken cancellationToken)
    {
        var gate = await scope.GateAsync(userId, projectId, ReportPermissions.View, cancellationToken);
        return new(
            gate,
            gate == ProjectScope.Gate.Allowed
                ? await ComputeAsync(facts, time, company.CompanyId, projectId, windowDays, cancellationToken)
                : null);
    }

    /// <summary>The computation, without the gate.</summary>
    internal static Task<CycleTimeReport> ComputeAsync(
        IDeliveryFacts facts,
        TimeProvider time,
        Guid? companyId,
        Guid projectId,
        int windowDays,
        CancellationToken cancellationToken) =>
        AnalyticsTrace.RunAsync(
            ReportingTelemetry.CycleTimeSpan,
            companyId,
            projectId,
            async () => Report(
                await facts.CompletedSinceAsync(projectId, time.GetUtcNow().AddDays(-windowDays), cancellationToken),
                windowDays),
            cancellationToken);

    // Biggest population first, then by name: two identical requests answer in one order.
    private static CycleTimeReport Report(IReadOnlyList<CompletedIssue> completed, int windowDays)
    {
        var bands = completed
            .GroupBy(issue => issue.TypeName, StringComparer.Ordinal)
            .Select(type => Band(type.Key, [.. type.Select(issue => issue.ElapsedDays).Order()]))
            .OrderByDescending(band => band.Count)
            .ThenBy(band => band.TypeName, StringComparer.Ordinal)
            .ToList();
        return new CycleTimeReport(bands, CycleTimeMeasuredFrom.CREATED, SufficiencyOf(completed.Count, windowDays), windowDays);
    }

    private static CycleTimeBand Band(string typeName, IReadOnlyList<double> sortedDays) =>
        new(sortedDays.Count, NearestRank(sortedDays, 50), NearestRank(sortedDays, 90), typeName);

    // Nearest rank, not interpolated: every value is a duration some issue actually took.
    private static double NearestRank(IReadOnlyList<double> sorted, int percentile)
    {
        var rank = (int)Math.Ceiling(percentile / 100.0 * sorted.Count);
        return sorted[rank - 1];
    }

    // Thin is an answer and the bands are still served: the reader decides whether four issues are enough.
    private static ReportSufficiency SufficiencyOf(int completed, int windowDays) =>
        completed < Enough
            ? new(
                completed,
                $"Only {completed}{(completed == 1 ? " issue was" : " issues were")} completed in the last {windowDays} days — too few to report a median.",
                false)
            : new(completed, null, true);
}
