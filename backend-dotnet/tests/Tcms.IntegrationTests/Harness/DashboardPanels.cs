using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads one dashboard response the way the Java test's static helpers did (plan 027 Q7): the lifecycle total, a tile, a bar, a segment and a day of the
/// activity series by key, and the filter a tile or segment carries — typed <c>object</c> in the contract, so a <see cref="JsonElement"/> here.
/// </summary>
public static class DashboardPanels
{
    /// <summary>Every case counted by the lifecycle tiles — the number every other rollup must land on.</summary>
    public static int Total(RepositoryDashboard dashboard) => dashboard.Lifecycle.Sum(tile => tile.Count);

    public static IReadOnlyList<string> Keys(IReadOnlyList<DashboardTile> tiles) => tiles.Select(tile => tile.Key).ToList();

    public static DashboardTile Tile(IReadOnlyList<DashboardTile> tiles, string key) =>
        tiles.SingleOrDefault(tile => tile.Key == key) ?? throw new InvalidOperationException($"no '{key}' tile — carried {string.Join(", ", Keys(tiles))}");

    public static IReadOnlyList<string> Labels(IReadOnlyList<DashboardBreakdown> bars) => bars.Select(bar => bar.Label).ToList();

    public static DashboardBreakdown Bar(IReadOnlyList<DashboardBreakdown> bars, Guid id) =>
        bars.SingleOrDefault(bar => bar.Id == id.ToString("D")) ?? throw new InvalidOperationException($"no bar {id} — carried {string.Join(", ", bars.Select(bar => bar.Id))}");

    public static int BarTotal(DashboardBreakdown bar) => bar.Segments.Sum(segment => segment.Count);

    /// <summary>A bar's total, or zero when the panel has no such bar.</summary>
    public static int BarTotal(IReadOnlyList<DashboardBreakdown> bars, Guid id) =>
        bars.Where(bar => bar.Id == id.ToString("D")).Select(BarTotal).SingleOrDefault();

    public static IReadOnlyList<string> SegmentKeys(DashboardBreakdown bar) => bar.Segments.Select(segment => segment.Key).ToList();

    public static Segments Segment(DashboardBreakdown bar, string key) =>
        bar.Segments.SingleOrDefault(segment => segment.Key == key) ?? throw new InvalidOperationException($"bar {bar.Id} has no segment {key}");

    public static IReadOnlyList<DateOnly> Dates(RepositoryDashboard dashboard) => dashboard.RecentActivity.Select(DayOf).ToList();

    /// <summary>The thirty consecutive days ending <paramref name="today"/>, oldest first.</summary>
    public static IReadOnlyList<DateOnly> ThirtyDaysEnding(DateOnly today) => Enumerable.Range(0, 30).Select(offset => today.AddDays(offset - 29)).ToList();

    public static int CreatedOn(RepositoryDashboard dashboard, DateOnly day) => PointOn(dashboard, day).Created;

    public static int ModifiedOn(RepositoryDashboard dashboard, DateOnly day) => PointOn(dashboard, day).Modified;

    /// <summary>The keys a tile's or segment's filter names.</summary>
    public static IReadOnlyList<string> FilterKeys(object filter) => ((JsonElement)filter).EnumerateObject().Select(property => property.Name).ToList();

    /// <summary>The first value of one filter key, whether it is an array or a scalar.</summary>
    public static string FilterValue(object filter, string key)
    {
        var value = ((JsonElement)filter).GetProperty(key);
        return Texts(value).First();
    }

    /// <summary>The filter as the SPA sends it: an array is the parameter repeated, a scalar is one parameter.</summary>
    public static CaseQuery QueryOf(object filter) =>
        CaseQuery.Of(((JsonElement)filter).EnumerateObject().SelectMany(property => Texts(property.Value).Select(text => (property.Name, text))).ToArray());

    /// <summary>
    /// The calendar day a point names. The generated <c>DateFormatConverter</c> reads <c>2026-11-18</c> with <c>DateTimeOffset.Parse</c>, which puts it at midnight
    /// in the machine's own zone, so <c>UtcDateTime</c> is the day before wherever the zone is east of UTC; the wall-clock date is the one served.
    /// </summary>
    private static DateOnly DayOf(RecentActivity point) => DateOnly.FromDateTime(point.Date.DateTime);

    private static RecentActivity PointOn(RepositoryDashboard dashboard, DateOnly day) =>
        dashboard.RecentActivity.SingleOrDefault(point => DayOf(point) == day)
        ?? throw new InvalidOperationException($"{day} is not in the thirty-day window the response returned");

    private static IEnumerable<string> Texts(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().SelectMany(Texts) : [value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()];
}
