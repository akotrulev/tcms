using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tcms.Tracker.Refinement;

/// <summary>One stored need: <c>{"itemId": …}</c> or <c>{"issueKey": …}</c>.</summary>
internal sealed record StoredNeed(Guid? ItemId, string? IssueKey);

/// <summary>
/// The codec of the refinement tables' jsonb columns, and the only place their shape is known. A value of another shape was
/// edited by hand and throws: an empty list would silently drop what was proposed.
/// </summary>
internal static class RefinementColumns
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string ToJson(IReadOnlyList<string> texts) => JsonSerializer.Serialize(texts, Json);

    public static string ToJson(IReadOnlyList<StoredNeed> needs) => JsonSerializer.Serialize(needs, Json);

    public static IReadOnlyList<string> Texts(string stored) => Parse<string>(stored);

    public static IReadOnlyList<StoredNeed> Needs(string stored) => Parse<StoredNeed>(stored);

    private static List<T> Parse<T>(string stored) => JsonSerializer.Deserialize<List<T>>(stored, Json) ?? [];
}
