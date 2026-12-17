using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Dashboard;

/// <summary>
/// One project's dashboard — the Java <c>DashboardService</c>: lifecycle tiles, the health panel, bars by feature, owner and last result, automation
/// coverage and thirty days of activity. Every figure is a tally over <see cref="CaseSpecifications.Matching"/> with no filter, and every tile and segment carries
/// the filter that lists exactly the cases it counted. <c>null</c> is a bodiless 404: an absent project, another company's and an ungranted one alike.
/// </summary>
internal sealed class DashboardService(
    TcmsDbContext db,
    ProjectScope gate,
    IProjectClassification classification,
    CaseSearch search,
    DashboardTallies tallies,
    CaseOwners owners,
    ICompanyContext company,
    TimeProvider time)
{
    /// <summary>The days the activity panel covers, today's included.</summary>
    public const int ActivityDays = 30;

    /// <summary>The segment of a last-result bar for the cases no result was ever recorded for.</summary>
    public const string NeverRun = "NEVER_RUN";

    public async Task<RepositoryDashboard?> DashboardAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        if (!await gate.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var now = time.GetUtcNow();
        var liveSuites = await LiveSuites.OfProjectAsync(db, projectId, cancellationToken);
        var request = CaseQuery.Unfiltered();
        var scope = new CaseScope([projectId], null, [.. liveSuites.Select(suite => suite.Id)], true, true, null, null, null);
        var vocabularies = await classification.VocabularyAsync(projectId, cancellationToken);
        var featureLabels = FeatureLabels(vocabularies);

        return new RepositoryDashboard(
            await AutomationAsync(request, scope, cancellationToken),
            await ByFeatureAsync(request, scope, featureLabels, cancellationToken),
            await ByLastRunAsync(request, scope, featureLabels, cancellationToken),
            await ByOwnerAsync(companyId, request, scope, cancellationToken),
            now,
            Health(await search.TallyHealthAsync(request, scope, cancellationToken)),
            await HealthComputedAtAsync(projectId, cancellationToken),
            Lifecycle(await search.TallyAsync(request, scope, CaseSearch.FacetColumn.LifecycleStatus, cancellationToken)),
            await ActivityAsync(request, scope, now, cancellationToken));
    }

    /// <summary>A tile for every lifecycle status, zero included: the pipeline's shape is the point, and a missing stage reads as a broken panel.</summary>
    internal static IReadOnlyList<DashboardTile> Lifecycle(IReadOnlyDictionary<string, int> counts) =>
        [.. Enum.GetValues<LifecycleStatus>().Select(status => new DashboardTile(
            counts.GetValueOrDefault(CaseSpecifications.WireName(status)),
            Filter(("lifecycleStatus", new[] { CaseSpecifications.WireName(status) })),
            CaseSpecifications.WireName(status),
            status == LifecycleStatus.IN_REVIEW ? HealthSignalSeverity.INFO : HealthSignalSeverity.NEUTRAL))];

    /// <summary>
    /// A tile for each signal somebody raises, worst first and the bigger count first within a severity. A signal at zero has no tile, the opposite of the
    /// lifecycle rule: this is an open-ended set of things that are wrong, and eleven empty filters would bury the one that matters. The ranking is the answer's,
    /// not the client's: a second copy of it in the SPA is a second thing to drift.
    /// </summary>
    internal static IReadOnlyList<DashboardTile> Health(IReadOnlyDictionary<HealthSignal, int> counts) =>
        [.. HealthSignals.All
            .Select(entry => (Entry: entry, Count: counts.GetValueOrDefault(entry.Signal)))
            .Where(raised => raised.Count > 0)
            .Select(raised => new DashboardTile(
                raised.Count,
                Filter(("healthSignal", new[] { CaseSpecifications.WireName(raised.Entry.Signal) })),
                CaseSpecifications.WireName(raised.Entry.Signal),
                raised.Entry.Severity))
            .OrderBy(tile => tile.Severity)
            .ThenByDescending(tile => tile.Count)];

    private async Task<DateTimeOffset?> HealthComputedAtAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var latest = await db.Set<CaseHealth>().AsNoTracking()
            .Where(health => health.ProjectId == projectId)
            .MaxAsync(health => (DateTime?)health.ComputedAt, cancellationToken);
        return Wire.Instant(latest);
    }

    private async Task<IReadOnlyList<DashboardBreakdown>> ByFeatureAsync(
        CaseQuery request, CaseScope scope, IReadOnlyDictionary<Guid, string> labels, CancellationToken cancellationToken)
    {
        var counts = await tallies.ByClassificationAsync(request, scope, [.. labels.Keys], cancellationToken);
        return OrderedByTotal(counts.Select(entry => new DashboardBreakdown(
            entry.Key.ToString(),
            labels[entry.Key],
            SegmentsOf(entry.Value, status => Filter(("featureId", entry.Key.ToString()), ("lifecycleStatus", new[] { status }))))));
    }

    private async Task<IReadOnlyList<DashboardBreakdown>> ByLastRunAsync(
        CaseQuery request, CaseScope scope, IReadOnlyDictionary<Guid, string> labels, CancellationToken cancellationToken)
    {
        var valueIds = labels.Keys.ToList();
        var kinds = await tallies.ByClassificationAndLastRunAsync(request, scope, valueIds, cancellationToken);
        var totals = await tallies.TotalsByClassificationAsync(request, scope, valueIds, cancellationToken);
        var bars = new List<DashboardBreakdown>(totals.Count);
        foreach (var (valueId, total) in totals)
        {
            var counted = kinds.GetValueOrDefault(valueId) ?? new Dictionary<string, int>();
            var segments = new List<Segments>();
            var recorded = 0;
            foreach (var kind in Enum.GetValues<StatusKind>().Select(kind => CaseSpecifications.WireName(kind)))
            {
                var count = counted.GetValueOrDefault(kind);
                recorded += count;
                if (count > 0)
                {
                    segments.Add(new Segments(count, Filter(("featureId", valueId.ToString())), kind));
                }
            }

            var neverRun = total - recorded;
            if (neverRun > 0)
            {
                segments.Add(new Segments(
                    neverRun,
                    Filter(("featureId", valueId.ToString()), ("healthSignal", new[] { CaseSpecifications.WireName(HealthSignal.NEVER_EXECUTED) })),
                    NeverRun));
            }

            if (segments.Count > 0)
            {
                bars.Add(new DashboardBreakdown(valueId.ToString(), labels[valueId], segments));
            }
        }

        return OrderedByTotal(bars);
    }

    /// <summary>Each Feature value and the " › "-joined names of its ancestors: "Payments › Refunds", because "Refunds" alone is ambiguous.</summary>
    internal static IReadOnlyDictionary<Guid, string> FeatureLabels(IReadOnlyList<ClassificationDimension> vocabularies)
    {
        var labels = new Dictionary<Guid, string>();
        foreach (var dimension in vocabularies.Where(dimension => dimension.Key == DimensionKeys.Feature))
        {
            foreach (var value in dimension.Values)
            {
                labels[value.Id] = LabelOf(value, dimension.Values);
            }
        }

        return labels;
    }

    private static string LabelOf(ClassificationValue value, IReadOnlyList<ClassificationValue> all)
    {
        var byId = all.ToDictionary(candidate => candidate.Id);
        var names = new List<string>();
        var current = value;
        while (current is not null && names.Count <= all.Count)
        {
            names.Insert(0, current.Name);
            current = current.ParentId is { } parent ? byId.GetValueOrDefault(parent) : null;
        }

        return string.Join(" › ", names);
    }

    private async Task<IReadOnlyList<DashboardBreakdown>> ByOwnerAsync(
        Guid companyId, CaseQuery request, CaseScope scope, CancellationToken cancellationToken)
    {
        var counts = await tallies.ByOwnerAsync(request, scope, cancellationToken);
        var people = await owners.ResolveAsync(companyId, [.. counts.Keys], cancellationToken);
        var bars = new List<DashboardBreakdown>(counts.Count);
        foreach (var (ownerId, byStatus) in counts)
        {
            if (people[ownerId] is not { } person)
            {
                continue;
            }

            bars.Add(new DashboardBreakdown(
                ownerId.ToString(),
                person.DisplayName,
                SegmentsOf(byStatus, status => Filter(("ownerId", ownerId.ToString()), ("lifecycleStatus", new[] { status })))));
        }

        return OrderedByTotal(bars);
    }

    /// <summary>One segment per lifecycle status the bar has cases in, in the pipeline's order.</summary>
    private static List<Segments> SegmentsOf(IReadOnlyDictionary<string, int> counts, Func<string, object> filter) =>
        [.. Enum.GetValues<LifecycleStatus>()
            .Select(status => CaseSpecifications.WireName(status))
            .Where(status => counts.GetValueOrDefault(status) > 0)
            .Select(status => new Segments(counts[status], filter(status), status))];

    /// <summary>Biggest bar first, then by label, ordinally: the Java <c>String.compareTo</c>.</summary>
    private static List<DashboardBreakdown> OrderedByTotal(IEnumerable<DashboardBreakdown> bars) =>
        [.. bars.OrderByDescending(bar => bar.Segments.Sum(segment => segment.Count)).ThenBy(bar => bar.Label, StringComparer.Ordinal)];

    /// <summary>
    /// The automatable share: automated of everything but "not automatable", to one decimal. Rounded half up, as the Java <c>Math.round</c> does, where
    /// <see cref="Math.Round(double)"/> would take the even neighbour.
    /// </summary>
    private async Task<AutomationCoverage> AutomationAsync(CaseQuery request, CaseScope scope, CancellationToken cancellationToken)
    {
        var counts = await search.TallyAsync(request, scope, CaseSearch.FacetColumn.AutomationStatus, cancellationToken);
        return CoverageOf(
            counts.GetValueOrDefault(CaseSpecifications.WireName(AutomationStatus.AUTOMATED)),
            counts.GetValueOrDefault(CaseSpecifications.WireName(AutomationStatus.TO_BE_AUTOMATED)),
            counts.GetValueOrDefault(CaseSpecifications.WireName(AutomationStatus.MANUAL)),
            counts.GetValueOrDefault(CaseSpecifications.WireName(AutomationStatus.NOT_AUTOMATABLE)));
    }

    internal static AutomationCoverage CoverageOf(int automated, int toBeAutomated, int manual, int notAutomatable)
    {
        var automatable = automated + toBeAutomated + manual;
        return new AutomationCoverage(
            automated,
            automatable == 0 ? 0.0 : Math.Floor((automated * 1000.0 / automatable) + 0.5) / 10.0,
            manual,
            notAutomatable,
            toBeAutomated);
    }

    /// <summary>A point for each of the last thirty UTC days, today's included, zero days too: a gap in the axis is a chart that skips a day.</summary>
    private async Task<IReadOnlyList<RecentActivity>> ActivityAsync(CaseQuery request, CaseScope scope, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var from = today.AddDays(-(ActivityDays - 1));
        var since = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var created = PerDay(await tallies.CreationTimesAsync(request, scope, since, cancellationToken));
        var modified = PerDay(await tallies.EditTimesAsync(request, scope, since, cancellationToken));
        return [.. Enumerable.Range(0, ActivityDays).Select(offset =>
        {
            var day = from.AddDays(offset);
            return new RecentActivity(created.GetValueOrDefault(day), new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), modified.GetValueOrDefault(day));
        })];
    }

    private static Dictionary<DateOnly, int> PerDay(IEnumerable<DateTime> moments) =>
        moments.GroupBy(moment => DateOnly.FromDateTime(moment)).ToDictionary(group => group.Key, group => group.Count());

    /// <summary>A filter as the case list's query string reads it: the parameter names and values of <c>GET …/cases</c>.</summary>
    private static Dictionary<string, object> Filter(params (string Key, object Value)[] entries) =>
        entries.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
}
