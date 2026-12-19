using System.Text.Json;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The codec of <c>import_run.status_mapping</c> and <c>people</c>. Its options are its own, so nothing about the wire's can
/// change what a stored report means; the member names are the ones the Java wrote.
/// </summary>
internal static class ImportReportColumns
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string ToJson<T>(IReadOnlyList<T> rows) => JsonSerializer.Serialize(rows, Json);

    /// <exception cref="InvalidOperationException">The column does not hold this shape: an empty list would be a report
    /// saying nothing was mapped.</exception>
    public static IReadOnlyList<T> Parse<T>(string stored)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(stored, Json) ?? [];
        }
        catch (JsonException unreadable)
        {
            throw new InvalidOperationException("import_run holds a JSON document this build cannot read", unreadable);
        }
    }
}
