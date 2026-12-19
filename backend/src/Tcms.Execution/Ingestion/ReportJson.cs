using System.Text.Json;

namespace Tcms.Execution.Ingestion;

/// <summary>The only JSON read of a posted report — the Java <c>ReportJson</c>.</summary>
internal static class ReportJson
{
    private const string Unreadable = "That report could not be read as JSON.";

    // Jackson's nesting limit: an Allure result nests its steps.
    private static readonly JsonDocumentOptions Options = new() { MaxDepth = 1000 };

    public static JsonDocument Parse(string report)
    {
        try
        {
            return JsonDocument.Parse(report, Options);
        }
        catch (JsonException cause)
        {
            throw new MalformedReportException(Unreadable, cause);
        }
    }

    /// <summary>The member, or an undefined element when there is none or <paramref name="node"/> is not an object.</summary>
    public static JsonElement Member(this JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value) ? value : default;

    public static IEnumerable<JsonElement> Items(this JsonElement node) =>
        node.ValueKind == JsonValueKind.Array ? node.EnumerateArray() : [];

    /// <summary>A scalar member's text, trimmed; null when absent, null, blank or not a scalar.</summary>
    /// <exception cref="MalformedReportException">The text holds what no column can: a NUL or half a surrogate pair.</exception>
    public static string? Text(this JsonElement node, string name)
    {
        var value = node.Member(name);
        var text = value.ValueKind switch
        {
            JsonValueKind.String => Decoded(value),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
            _ => null,
        };
        return ReportText.TrimToNull(text);
    }

    /// <summary>A numeric member as a whole number, a fraction truncated; null when absent or not a number.</summary>
    public static long? Number(this JsonElement node, string name)
    {
        var value = node.Member(name);
        if (value.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        return value.TryGetInt64(out var whole) ? whole : long.CreateSaturating(value.GetDouble());
    }

    private static string Decoded(JsonElement value)
    {
        try
        {
            var text = value.GetString() ?? string.Empty;
            return text.Contains('\0', StringComparison.Ordinal) ? throw new MalformedReportException(Unreadable) : text;
        }
        catch (InvalidOperationException cause)
        {
            throw new MalformedReportException(Unreadable, cause);
        }
    }
}
