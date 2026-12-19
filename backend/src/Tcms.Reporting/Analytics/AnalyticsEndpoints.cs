using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Reporting.Analytics;

/// <summary>
/// <c>/projects/{projectId}/analytics</c> — the Java <c>AnalyticsController</c>. Unlike a report these answer in the request: a
/// screen's release or window picker changes them. A window the contract does not offer is refused, never clamped.
/// </summary>
public static class AnalyticsEndpoints
{
    private const string Analytics = "/projects/{projectId:guid}/analytics";

    private const int DefaultWindowDays = 90;
    private const int DefaultWindowWeeks = 12;

    private static readonly int[] CycleTimeWindows = [30, 90, 180];
    private static readonly int[] FlowWindows = [8, 12, 26];

    public static RouteGroupBuilder MapAnalyticsEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Analytics + "/burn-up", BurnUpAsync);
        api.MapGet(Analytics + "/cycle-time", CycleTimeAsync);
        api.MapGet(Analytics + "/flow", FlowAsync);
        return api;
    }

    internal static async Task<IResult> BurnUpAsync(
        Guid projectId, Guid releaseId, HttpContext http, BurnUpService burnUp, CancellationToken cancellationToken) =>
        Answer(await burnUp.OfAsync(http.User.UserId(), projectId, releaseId, cancellationToken));

    internal static async Task<IResult> CycleTimeAsync(
        Guid projectId, string? days, HttpContext http, CycleTimeService cycleTime, CancellationToken cancellationToken) =>
        TryWindow(days, DefaultWindowDays, CycleTimeWindows, out var window)
            ? Answer(await cycleTime.OfAsync(http.User.UserId(), projectId, window, cancellationToken))
            : NotOffered("days", CycleTimeWindows);

    internal static async Task<IResult> FlowAsync(
        Guid projectId, string? weeks, HttpContext http, FlowService flow, CancellationToken cancellationToken) =>
        TryWindow(weeks, DefaultWindowWeeks, FlowWindows, out var window)
            ? Answer(await flow.OfAsync(http.User.UserId(), projectId, window, cancellationToken))
            : NotOffered("weeks", FlowWindows);

    /// <summary>
    /// The asked-for window, or <paramref name="fallback"/> when none was: an empty <c>?days=</c> asks for none, as the Java
    /// binds it, where an <c>int?</c> parameter would refuse it.
    /// </summary>
    internal static bool TryWindow(string? asked, int fallback, int[] offered, out int window)
    {
        window = fallback;
        return string.IsNullOrEmpty(asked)
            || (int.TryParse(asked, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out window) && offered.Contains(window));
    }

    internal static IResult Answer<TReport>(AnalyticsRead<TReport> read)
        where TReport : class => read switch
        {
            { Gate: ProjectScope.Gate.Denied } => ProblemResults.Forbidden(ReportPermissions.MayNotView),
            { Report: { } report } => Results.Ok(report),
            _ => Results.NotFound(),
        };

    private static ProblemResult NotOffered(string field, int[] offered) =>
        ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>
        {
            [field] = [$"Must be one of [{string.Join(", ", offered)}]."],
        });
}
