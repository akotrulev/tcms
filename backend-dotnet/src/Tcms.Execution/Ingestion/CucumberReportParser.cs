using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>Cucumber's JSON formatter: features, scenarios and their steps — the Java <c>CucumberReportParser</c>.</summary>
internal sealed class CucumberReportParser : IReportParser
{
    private const long NanosecondsPerMillisecond = 1_000_000;

    public ReportFormat Format => ReportFormat.CUCUMBER;

    public IReadOnlyList<IngestedResult> Parse(string report)
    {
        using var document = ReportJson.Parse(report);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new MalformedReportException("That does not look like a Cucumber report — expected an array of features.");
        }

        var results = new List<IngestedResult>();
        foreach (var feature in document.RootElement.Items())
        {
            var featureName = feature.Text("name") ?? feature.Text("uri");
            foreach (var element in feature.Member("elements").Items())
            {
                if (element.Text("type") is { } type && !type.Equals("scenario", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (element.Text("name") is { } name)
                {
                    results.Add(Scenario(featureName, name, element));
                }
            }
        }

        return results;
    }

    /// <summary>
    /// The worst step is the verdict: every step after a failure is marked skipped. The message is the first error's. A scenario
    /// with no steps ran nothing, so it is skipped rather than passed.
    /// </summary>
    private static IngestedResult Scenario(string? featureName, string name, JsonElement element)
    {
        IngestedOutcome? worst = null;
        string? message = null;
        long? nanoseconds = null;
        foreach (var step in element.Member("steps").Items())
        {
            var result = step.Member("result");
            var outcome = OutcomeOf(result.Text("status"));
            if (worst is not { } held || outcome.Severity() > held.Severity())
            {
                worst = outcome;
            }

            if (message is null && result.Text("error_message") is { } error)
            {
                message = Keyword(step) + error;
            }

            if (result.Number("duration") is { } duration)
            {
                nanoseconds = long.CreateSaturating((Int128)(nanoseconds ?? 0) + duration);
            }
        }

        return new IngestedResult(
            featureName, name, worst ?? IngestedOutcome.SKIPPED, nanoseconds / NanosecondsPerMillisecond, message);
    }

    private static string Keyword(JsonElement step)
    {
        var keyword = step.Text("keyword");
        var name = step.Text("name");
        return keyword is null && name is null
            ? string.Empty
            : ReportText.Trim((keyword is null ? string.Empty : keyword + " ") + name) + ": ";
    }

    private static IngestedOutcome OutcomeOf(string? status) => status?.ToLowerInvariant() switch
    {
        "passed" => IngestedOutcome.PASSED,
        "failed" => IngestedOutcome.FAILED,
        "skipped" => IngestedOutcome.SKIPPED,
        // Undefined, pending and ambiguous glue is not a decision not to run.
        _ => IngestedOutcome.ERRORED,
    };
}
