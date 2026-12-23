using System.Text.Json;

namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>
/// The codec of <c>runbook_revision.carries</c> and <c>case_keys</c>, and the only place those columns' shapes are known.
/// </summary>
internal static class RevisionColumns
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <exception cref="InvalidOperationException">The column does not hold this shape.</exception>
    public static IReadOnlyList<StoredCarry> Carries(string stored) => Parse<StoredCarry>(stored, "carries");

    /// <exception cref="InvalidOperationException">The column does not hold this shape.</exception>
    public static IReadOnlyList<string> CaseKeys(string stored) => Parse<string>(stored, "case_keys");

    public static string ToJson(IReadOnlyList<StoredCarry> carries) => JsonSerializer.Serialize(carries, Json);

    public static string ToJson(IReadOnlyList<string> caseKeys) => JsonSerializer.Serialize(caseKeys, Json);

    private static IReadOnlyList<T> Parse<T>(string stored, string column)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(stored, Json) ?? [];
        }
        catch (JsonException unreadable)
        {
            throw new InvalidOperationException($"runbook_revision.{column} does not hold this module's shape", unreadable);
        }
    }
}
