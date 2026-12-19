using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tcms.Reporting;

/// <summary>
/// The parameter object a report was asked for, and the one place a bad one is refused — the Java <c>ReportParameters</c>.
/// Every refusal is an <see cref="ArgumentException"/> whose message is written to be shown to the client: it names the
/// parameter and never echoes the whole body.
/// </summary>
/// <remarks>
/// A list parameter that is absent and one sent empty are the same answer, "do not narrow on this": the other reading turns
/// <c>{"planIds": []}</c> into a clean report of nothing.
/// </remarks>
public sealed partial class ReportParameters
{
    // Non-ASCII stays verbatim, as Jackson writes it; the renderers do the escaping their medium needs.
    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly OrderedDictionary<string, JsonElement> values;

    private ReportParameters(OrderedDictionary<string, JsonElement> values) => this.values = values;

    /// <summary>Parses the raw JSON text stored on the job; a blank text is an empty object.</summary>
    public static ReportParameters Parse(string json)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            root = document.RootElement.Clone();
        }
        catch (JsonException failure)
        {
            throw ReportRefusal.Because("Report parameters are not valid JSON", failure);
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw ReportRefusal.Because($"Report parameters must be a JSON object, not {TypeName(root.ValueKind)}");
        }

        var values = new OrderedDictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
        {
            values[property.Name] = property.Value;
        }

        return new ReportParameters(values);
    }

    /// <summary>For a report asked for with no parameters.</summary>
    public static ReportParameters None() => new(new OrderedDictionary<string, JsonElement>(StringComparer.Ordinal));

    /// <summary>
    /// A saved definition's parameters with a request's written over them, as the JSON text a job is stored with. Shallow, key
    /// by key at the top level: a nested object is replaced whole.
    /// </summary>
    internal static string Merge(string baseJson, string overrideJson)
    {
        var merged = Parse(baseJson).values;
        foreach (var (name, value) in Parse(overrideJson).values)
        {
            merged[name] = value;
        }

        return JsonSerializer.Serialize(merged, Compact);
    }

    /// <summary>A required id. Absent, null and non-textual are one refusal: the parameter is not there in a usable form.</summary>
    internal Guid RequireUuid(string name)
    {
        if (!values.TryGetValue(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw ReportRefusal.Because($"This report needs a '{name}' parameter");
        }

        return Guid.TryParseExact(value.GetString(), "D", out var id)
            ? id
            : throw ReportRefusal.Because($"'{name}' is not a valid id");
    }

    /// <summary>Every parameter that was sent, unfiltered and unrenamed: the header's selection block.</summary>
    internal IReadOnlyList<ReportModel.Entry> Entries() =>
        [.. values.Select(field => new ReportModel.Entry(field.Key, TextOf(field.Value)))];

    /// <summary>An optional string parameter; null when absent, not a string or blank.</summary>
    internal string? OptionalText(string name) =>
        values.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { } text && !string.IsNullOrWhiteSpace(text)
            ? text
            : null;

    /// <summary>
    /// An optional list of ids; a single string is read as a list of one. A mistyped id is refused and never dropped, since a
    /// selection that quietly narrowed to four of five plans is a wrong number.
    /// </summary>
    internal IReadOnlyList<Guid> IdList(string name) =>
    [
        .. TextList(name).Select(value => Guid.TryParseExact(value, "D", out var id)
            ? id
            : throw ReportRefusal.Because($"'{name}' contains something that is not a valid id: {value}")),
    ];

    /// <summary>An optional list of strings, trimmed; blank and null elements are dropped.</summary>
    internal IReadOnlyList<string> TextList(string name)
    {
        if (!values.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return [];
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var single = value.GetString()!;
            return string.IsNullOrWhiteSpace(single) ? [] : [single.Trim()];
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            throw ReportRefusal.Because($"'{name}' must be a list");
        }

        var texts = new List<string>();
        foreach (var element in value.EnumerateArray().Where(element => element.ValueKind != JsonValueKind.Null))
        {
            if (element.ValueKind != JsonValueKind.String)
            {
                throw ReportRefusal.Because($"'{name}' must be a list of text values");
            }

            var text = element.GetString()!;
            if (!string.IsNullOrWhiteSpace(text))
            {
                texts.Add(text.Trim());
            }
        }

        return texts;
    }

    /// <summary>
    /// An optional instant bound, in UTC. Refused rather than ignored when unparseable: a dropped date range is a report over
    /// everything under a header that says the range was applied.
    /// </summary>
    internal DateTimeOffset? OptionalInstant(string name)
    {
        var text = OptionalText(name);
        if (text is null)
        {
            return null;
        }

        return InstantShape().IsMatch(text)
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var instant)
                ? instant.ToUniversalTime()
                : throw ReportRefusal.Because($"'{name}' must be an ISO-8601 instant such as 2026-08-01T00:00:00Z");
    }

    private static string TextOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.Object or JsonValueKind.Array => JsonSerializer.Serialize(value, Compact),
        _ => value.GetRawText(),
    };

    private static string TypeName(JsonValueKind kind) =>
        kind is JsonValueKind.True or JsonValueKind.False ? "BOOLEAN" : kind.ToString().ToUpperInvariant();

    // DateTimeOffset alone would take a bare date, or a time with no offset, and assume this machine's zone.
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d{1,7})?(Z|[+-]\d{2}:\d{2})$", RegexOptions.IgnoreCase)]
    private static partial Regex InstantShape();
}
