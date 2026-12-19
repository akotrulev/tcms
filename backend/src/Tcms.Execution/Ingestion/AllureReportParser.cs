using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>Allure's per-test result objects, one or an array of them — the Java <c>AllureReportParser</c>.</summary>
internal sealed class AllureReportParser : IReportParser
{
    public ReportFormat Format => ReportFormat.ALLURE;

    public IReadOnlyList<IngestedResult> Parse(string report)
    {
        using var document = ReportJson.Parse(report);
        var results = new List<IngestedResult>();
        foreach (var node in ResultsIn(document.RootElement))
        {
            if ((node.Text("name") ?? node.Text("fullName")) is not { } name)
            {
                continue;
            }

            results.Add(new IngestedResult(
                Label(node, "testClass"), name, OutcomeOf(node.Text("status")), Duration(node), Message(node)));
        }

        return results;
    }

    private static IEnumerable<JsonElement> ResultsIn(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root.Items();
        }

        if (root.Member("name").ValueKind != JsonValueKind.Undefined
            || root.Member("fullName").ValueKind != JsonValueKind.Undefined
            || root.Member("uuid").ValueKind != JsonValueKind.Undefined)
        {
            return [root];
        }

        throw new MalformedReportException("That does not look like an Allure report — expected an array of result objects.");
    }

    private static IngestedOutcome OutcomeOf(string? status) => status?.ToLowerInvariant() switch
    {
        "passed" => IngestedOutcome.PASSED,
        "failed" => IngestedOutcome.FAILED,
        "broken" => IngestedOutcome.ERRORED,
        "skipped" => IngestedOutcome.SKIPPED,
        // "unknown" is a real Allure status, and not a pass.
        _ => IngestedOutcome.ERRORED,
    };

    private static string? Label(JsonElement node, string name) =>
        node.Member("labels").Items().Where(label => label.Text("name") == name).Select(label => label.Text("value")).FirstOrDefault();

    private static long? Duration(JsonElement node) =>
        node.Number("start") is { } start && node.Number("stop") is { } stop && stop >= start
            ? long.CreateSaturating((Int128)stop - start)
            : null;

    private static string? Message(JsonElement node)
    {
        var details = node.Member("statusDetails");
        var message = details.Text("message");
        var trace = details.Text("trace");
        if (message is null)
        {
            return trace;
        }

        return trace is null ? message : message + "\n" + trace;
    }
}
