using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.Reporting.Analytics;

/// <summary>
/// Done (moved in) against total scope (targeting or in) for one release, week by week — the Java <c>BurnUpService</c>. The point of the chart is the step
/// where scope arrived after the release was created, so a team does not read as going backwards for no visible reason.
/// </summary>
internal sealed class BurnUpService(ProjectScope scope, ICompanyContext company, IDeliveryFacts facts, TimeProvider time)
{
    public async Task<AnalyticsRead<BurnUpReport>> OfAsync(
        Guid userId, Guid projectId, Guid releaseId, CancellationToken cancellationToken)
    {
        var gate = await scope.GateAsync(userId, projectId, ReportPermissions.View, cancellationToken);
        return new(
            gate,
            gate == ProjectScope.Gate.Allowed
                ? await ComputeAsync(facts, time, company.CompanyId, projectId, releaseId, cancellationToken)
                : null);
    }

    /// <summary>The computation, without the gate. Null when the release id names nothing in this project.</summary>
    internal static Task<BurnUpReport?> ComputeAsync(
        IDeliveryFacts facts,
        TimeProvider time,
        Guid? companyId,
        Guid projectId,
        Guid releaseId,
        CancellationToken cancellationToken) =>
        AnalyticsTrace.RunAsync(
            ReportingTelemetry.BurnUpSpan,
            companyId,
            projectId,
            async () =>
            {
                var release = await facts.ReleaseAsync(projectId, releaseId, cancellationToken);
                return release is null
                    ? null
                    : Report(
                        release,
                        await facts.ReleaseScopeAsync(projectId, releaseId, cancellationToken),
                        DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
            },
            cancellationToken);

    // Added late means assigned strictly after, as the readiness page counts it: the same instant is original scope.
    private static BurnUpReport Report(ReleaseBaseline release, IReadOnlyList<ReleaseIssue> issues, DateOnly today)
    {
        var done = issues.Count(issue => issue.IncludedAt is not null);
        var addedLate = issues.Count(issue => issue.AssignedAt > release.CreatedAt);
        var sufficiency = SufficiencyOf(issues.Count, addedLate, release.Closed);
        return new BurnUpReport(
            issues.Count,
            done,
            sufficiency.Sufficient ? Weekly(release.CreatedAt, issues, today) : [],
            release.CreatedAt,
            release.ReleaseId,
            release.Version,
            addedLate,
            sufficiency);
    }

    // Both refusals answer 200. The second is an imported project: the importer creates a closed release and then the
    // issues, so all of them read as added late and the chart would say something true and useless. An open release
    // exists before its issues by design (plan 036), so late scope there is the plan, not an import.
    private static ReportSufficiency SufficiencyOf(int counted, int addedLate, bool closed)
    {
        if (counted == 0)
        {
            return new(0, "No story-level issue is targeting this release yet.", false);
        }

        return closed && addedLate == counted
            ? new(
                counted,
                "Every issue was assigned after this release was created — the original-scope baseline is the import, not a plan.",
                false)
            : new(counted, null, true);
    }

    // One point a week from the release's creation, and today always the last: a burn-up that stops short of now is
    // one a reader distrusts. A clock skewed behind the release still gets its one point.
    private static List<BurnUpPoint> Weekly(DateTimeOffset from, IReadOnlyList<ReleaseIssue> issues, DateOnly today)
    {
        var start = DateOnly.FromDateTime(from.UtcDateTime);
        if (today < start)
        {
            return [PointAt(start, issues)];
        }

        var days = Enumerable.Range(0, ((today.DayNumber - start.DayNumber) / 7) + 1).Select(week => start.AddDays(week * 7)).ToList();
        if (days[^1] < today)
        {
            days.Add(today);
        }

        return [.. days.Select(day => PointAt(day, issues))];
    }

    // Both counts as at the end of the day, so an issue done that day is done on that point.
    private static BurnUpPoint PointAt(DateOnly day, IReadOnlyList<ReleaseIssue> issues)
    {
        var date = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var end = date.AddDays(1);
        var inScope = issues.Where(issue => issue.AssignedAt < end).ToList();
        return new BurnUpPoint(date, inScope.Count(issue => issue.IncludedAt < end), inScope.Count);
    }
}
