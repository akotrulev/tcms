using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>
/// The codec of <c>runbook_run.deviations</c> and <c>runbook_run_issue.not_run</c>, and the only place those columns' shapes
/// are known.
/// </summary>
internal static class RunColumns
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <exception cref="InvalidOperationException">The column does not hold this shape.</exception>
    public static IReadOnlyList<RunDeviation> Deviations(string stored) => Parse<RunDeviation>(stored, "deviations");

    /// <exception cref="InvalidOperationException">The column does not hold this shape.</exception>
    public static IReadOnlyList<string> NotRun(string stored) => Parse<string>(stored, "not_run");

    public static string ToJson(IReadOnlyList<RunDeviation> deviations) => JsonSerializer.Serialize(deviations, Json);

    public static string ToJson(IReadOnlyList<string> notRun) => JsonSerializer.Serialize(notRun, Json);

    private static IReadOnlyList<T> Parse<T>(string stored, string column)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(stored, Json) ?? [];
        }
        catch (JsonException unreadable)
        {
            throw new InvalidOperationException($"The column {column} does not hold this module's shape", unreadable);
        }
    }
}
