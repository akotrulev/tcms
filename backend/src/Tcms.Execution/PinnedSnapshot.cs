using System.Globalization;
using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.Execution;

/// <summary>
/// Reads a <c>test_case_version.snapshot</c> into a <see cref="PinnedCase"/> — the parsing half of the Java <c>CaseFacts</c>. An
/// older snapshot lacks members a newer one has, so every member is read as optional.
/// </summary>
internal static class PinnedSnapshot
{
    /// <exception cref="JsonException">The text is not JSON: the column is <c>jsonb</c>, so this is a corrupt row.</exception>
    public static PinnedCase Read(int versionNo, string snapshot)
    {
        using var document = JsonDocument.Parse(snapshot);
        var root = document.RootElement;
        return new PinnedCase(
            Text(root, "key"),
            Number(root, "keySeq"),
            Text(root, "title"),
            versionNo,
            Text(root, "stepFormat") == nameof(StepFormat.GHERKIN) ? StepFormat.GHERKIN : StepFormat.STRUCTURED,
            Conditions(root, "preconditions"),
            Conditions(root, "postconditions"),
            Steps(root));
    }

    private static List<PinnedStep> Steps(JsonElement root)
    {
        var steps = new List<PinnedStep>();
        foreach (var step in Elements(root, "steps"))
        {
            var position = Member(step, "position") is { ValueKind: JsonValueKind.Number } stored && stored.TryGetInt32(out var value)
                ? value
                : steps.Count + 1;
            steps.Add(new PinnedStep(
                Id(step, "id"),
                position,
                Text(step, "keyword"),
                // The contract requires `action`; an empty string is a step with nothing written in it, a real authored state.
                Text(step, "action") ?? string.Empty,
                Text(step, "testData"),
                Text(step, "expectedResult"),
                Text(step, "docString"),
                Table(step)));
        }

        return steps;
    }

    private static List<IReadOnlyList<string>>? Table(JsonElement step)
    {
        var rows = Elements(step, "dataTable")
            .Select(IReadOnlyList<string> (row) => row.ValueKind == JsonValueKind.Array ? [.. row.EnumerateArray().Select(Cell)] : [])
            .ToList();
        return rows.Count == 0 ? null : rows;
    }

    private static string Cell(JsonElement cell) => cell.ValueKind == JsonValueKind.Null ? string.Empty : AsText(cell);

    private static List<PinnedCondition> Conditions(JsonElement root, string name) =>
        [.. Elements(root, name).Select(condition => new PinnedCondition(
            Id(condition, "id"),
            (int)Number(condition, "position"),
            Id(condition, "conditionId"),
            Text(condition, "title"),
            [.. Elements(condition, "body").Select(AsText)],
            Flag(condition, "inline"),
            Flag(condition, "inherited"),
            Text(condition, "inheritedFrom")))];

    private static JsonElement? Member(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var member) ? member : null;

    private static IEnumerable<JsonElement> Elements(JsonElement element, string name) =>
        Member(element, name) is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray() : [];

    private static string? Text(JsonElement element, string name) =>
        Member(element, name) is { } member && member.ValueKind != JsonValueKind.Null ? AsText(member) : null;

    private static string AsText(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
            _ => string.Empty,
        };

    private static long Number(JsonElement element, string name) =>
        Member(element, name) is { ValueKind: JsonValueKind.Number } member && member.TryGetInt64(out var value) ? value : 0;

    private static bool Flag(JsonElement element, string name) => Member(element, name) is { ValueKind: JsonValueKind.True };

    private static Guid? Id(JsonElement element, string name) =>
        Text(element, name) is { } text ? Guid.Parse(text, CultureInfo.InvariantCulture) : null;
}
