using System.Globalization;
using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Execution.Plans;

/// <summary>
/// The stored JSON of a plan's criteria and of a configuration's attributes — the Java <c>PlanCriteria</c>. Scoring a criterion
/// against measured values arrives with the statistics (plan 028 B7).
/// </summary>
internal static class PlanCriteria
{
    /// <summary>What a plan can be gated on.</summary>
    public static readonly IReadOnlySet<string> Metrics = new HashSet<string>(
        ["pass_rate", "coverage", "open_critical", "cases_approved", "build_available"], StringComparer.Ordinal);

    public static bool IsKnownOperator(string? op) => op is ">=" or ">" or "<=" or "<" or "=" or "==" or "!=" or "<>";

    /// <summary>The criteria a column holds, none for a null one. An entry with no metric or operator is skipped.</summary>
    public static IReadOnlyList<Criterion> Parse(string? criteria)
    {
        if (string.IsNullOrWhiteSpace(criteria))
        {
            return [];
        }

        using var document = JsonDocument.Parse(criteria);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var parsed = new List<Criterion>();
        foreach (var entry in document.RootElement.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object))
        {
            if (Text(entry, "metric") is not { } metric || Text(entry, "op") is not { } op)
            {
                continue;
            }

            var value = entry.TryGetProperty("value", out var stored) && stored.ValueKind == JsonValueKind.Number ? stored.GetDouble() : 0d;
            parsed.Add(new Criterion(null, Text(entry, "label") ?? $"{metric} {op} {JavaNumber(value)}", null, metric, op, value));
        }

        return parsed;
    }

    /// <summary>The column's text, or null when the request sent no list.</summary>
    public static string? Serialize(IReadOnlyList<CriterionBody>? criteria) =>
        criteria is null ? null : JsonSerializer.Serialize(criteria, TcmsJson.Options);

    /// <summary>A configuration's attributes as text, a null one left out.</summary>
    public static IReadOnlyDictionary<string, string> Attributes(string? attributes)
    {
        var parsed = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(attributes))
        {
            return parsed;
        }

        using var document = JsonDocument.Parse(attributes);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return parsed;
        }

        foreach (var field in document.RootElement.EnumerateObject().Where(field => field.Value.ValueKind != JsonValueKind.Null))
        {
            parsed[field.Name] = field.Value.ValueKind switch
            {
                JsonValueKind.String => field.Value.GetString() ?? string.Empty,
                JsonValueKind.Object or JsonValueKind.Array => string.Empty,
                _ => field.Value.GetRawText(),
            };
        }

        return parsed;
    }

    /// <summary>A number as the Java's default label spelled it: <c>90.0</c>, <c>99.5</c>, <c>1.0E7</c>.</summary>
    private static string JavaNumber(double value)
    {
        var magnitude = Math.Abs(value);
        if (magnitude != 0 && (magnitude < 1e-3 || magnitude >= 1e7))
        {
            return value.ToString("0.0###############E0", CultureInfo.InvariantCulture);
        }

        return value.ToString("0.0###############", CultureInfo.InvariantCulture);
    }

    private static string? Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText()
            : null;
}
