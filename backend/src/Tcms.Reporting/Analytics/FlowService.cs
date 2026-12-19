using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.Reporting.Analytics;

/// <summary>
/// Issues per status band, weekly — the Java <c>FlowService</c>. There are four bands: where a past date's status is recorded
/// nowhere the issue is <c>beforeCurrentStatus</c>, because counting it as not started would draw a guess as data.
/// </summary>
internal sealed class FlowService(ProjectScope scope, ICompanyContext company, IDeliveryFacts facts, TimeProvider time)
{
    /// <summary>The one issue-status kind that reads as in flight.</summary>
    private const string InProgress = "IN_PROGRESS";

    public async Task<AnalyticsRead<CumulativeFlowReport>> OfAsync(
        Guid userId, Guid projectId, int windowWeeks, CancellationToken cancellationToken)
    {
        var gate = await scope.GateAsync(userId, projectId, ReportPermissions.View, cancellationToken);
        return new(
            gate,
            gate == ProjectScope.Gate.Allowed
                ? await ComputeAsync(facts, time, company.CompanyId, projectId, windowWeeks, cancellationToken)
                : null);
    }

    /// <summary>The computation, without the gate.</summary>
    internal static Task<CumulativeFlowReport> ComputeAsync(
        IDeliveryFacts facts,
        TimeProvider time,
        Guid? companyId,
        Guid projectId,
        int windowWeeks,
        CancellationToken cancellationToken) =>
        AnalyticsTrace.RunAsync(
            ReportingTelemetry.FlowSpan,
            companyId,
            projectId,
            async () =>
            {
                var today = new DateTimeOffset(time.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
                var population = await facts.FlowPopulationAsync(projectId, today.AddDays(1), cancellationToken);
                var points = Enumerable.Range(0, windowWeeks)
                    .Select(week => PointAt(today.AddDays(-7 * (windowWeeks - 1 - week)), population))
                    .ToList();
                return new CumulativeFlowReport(points, SufficiencyOf(points[0], population.Count), windowWeeks);
            },
            cancellationToken);

    // Done first, because done_at survives a reopen; then the current status, claimable only once the issue had
    // entered it; then the unknown. An issue of DONE kind reaching the second test finished later than this date.
    private static CumulativeFlowPoint PointAt(DateTimeOffset date, IReadOnlyList<FlowIssue> population)
    {
        var end = date.AddDays(1);
        int notStarted = 0, inFlight = 0, done = 0, unknown = 0;
        foreach (var issue in population.Where(issue => issue.CreatedAt < end))
        {
            if (issue.DoneAt < end)
            {
                done++;
            }
            else if (issue.StatusEnteredAt < end)
            {
                if (issue.StatusKind == InProgress)
                {
                    inFlight++;
                }
                else
                {
                    notStarted++;
                }
            }
            else
            {
                unknown++;
            }
        }

        return new CumulativeFlowPoint(unknown, date, done, inFlight, notStarted);
    }

    // More than a third unknown at the oldest point and the report says so.
    private static ReportSufficiency SufficiencyOf(CumulativeFlowPoint oldest, int considered)
    {
        if (considered == 0)
        {
            return new(0, "This project has no issues yet.", false);
        }

        var atOldest = oldest.NotStarted + oldest.InFlight + oldest.Done + oldest.BeforeCurrentStatus;
        return oldest.BeforeCurrentStatus * 3 > atOldest
            ? new(considered, "More than a third of the issues at the start of this window have no recorded status for that date.", false)
            : new(considered, null, true);
    }
}
