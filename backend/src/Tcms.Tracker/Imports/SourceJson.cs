using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tcms.Tracker.Imports;

/// <summary>
/// Forgiving reads of a source system's documents, as Jackson's <c>path</c> and <c>asText</c>: a member that is absent or of
/// another shape reads as empty and never throws, so one odd field does not fail a whole import.
/// </summary>
internal static partial class SourceJson
{
    public static JsonElement Member(this JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value) ? value : default;

    /// <summary>An array's elements or an object's values; nothing for anything else.</summary>
    public static IEnumerable<JsonElement> Items(this JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.Array => node.EnumerateArray(),
        JsonValueKind.Object => node.EnumerateObject().Select(property => property.Value),
        _ => [],
    };

    public static IEnumerable<JsonProperty> Members(this JsonElement node) =>
        node.ValueKind == JsonValueKind.Object ? node.EnumerateObject() : [];

    /// <summary>A scalar as text; empty for null, absent, an object or an array.</summary>
    public static string Text(this JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.String => node.GetString() ?? string.Empty,
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => node.GetRawText(),
        _ => string.Empty,
    };

    public static int Number(this JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.Number when node.TryGetInt32(out var number) => number,
        JsonValueKind.String when int.TryParse(node.GetString(), CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => 0,
    };

    public static bool Flag(this JsonElement node) =>
        node.ValueKind == JsonValueKind.True || (node.ValueKind == JsonValueKind.String && node.GetString() == "true");

    /// <summary>A field nobody filled in: null, a blank string, <c>[]</c> or <c>{}</c>.</summary>
    public static bool HoldsNothing(this JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.Undefined or JsonValueKind.Null => true,
        JsonValueKind.String => string.IsNullOrWhiteSpace(node.GetString()),
        JsonValueKind.Array => node.GetArrayLength() == 0,
        JsonValueKind.Object => !node.EnumerateObject().Any(),
        _ => false,
    };

    /// <summary>
    /// A source timestamp in UTC, whose offset may have no colon (<c>+0000</c>); null when it cannot be read, because a comment
    /// with an unreadable date is still a comment somebody wrote.
    /// </summary>
    public static DateTimeOffset? Timestamp(this JsonElement node) =>
        DateTimeOffset.TryParse(
            OffsetWithoutColon().Replace(node.Text(), "$1:$2"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal,
            out var parsed)
            ? parsed.ToUniversalTime()
            : null;

    [GeneratedRegex(@"([+-][0-9]{2})([0-9]{2})\z")]
    private static partial Regex OffsetWithoutColon();
}
