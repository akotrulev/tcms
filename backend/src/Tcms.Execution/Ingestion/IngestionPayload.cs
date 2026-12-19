using System.Text.Json;
using System.Text.Json.Nodes;
using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>
/// <c>ingestion_job.raw_payload</c>: the parse and where each test landed, not the file. Written once by the ingestion and read
/// back for the unmatched names — the Java <c>IngestionService.payload</c> and <c>UnmatchedTests</c>.
/// </summary>
internal static class IngestionPayload
{
    public static string Write(IReadOnlyList<CaseMatch> matches, IReadOnlySet<Guid> recorded)
    {
        var results = new JsonArray();
        foreach (var match in matches)
        {
            var node = new JsonObject
            {
                ["name"] = match.Result.FullName,
                ["outcome"] = match.Result.Outcome.ToString(),
                ["match"] = match.Kind,
            };
            if (match.CaseId is { } caseId)
            {
                node["caseId"] = caseId.ToString("D");
                // Matched is not landed: the named run may not hold the case.
                node["recorded"] = recorded.Contains(caseId);
            }

            if (match.Result.DurationMs is { } duration)
            {
                node["durationMs"] = duration;
            }

            results.Add((JsonNode)node);
        }

        return new JsonObject { ["results"] = results }.ToJsonString();
    }

    /// <summary>
    /// The tests that produced no result, in report order. A payload that cannot be read answers none: the counts are columns
    /// and are served either way.
    /// </summary>
    public static IReadOnlyList<UnmatchedTest> Unmatched(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(stored);
            var unmatched = new List<UnmatchedTest>();
            foreach (var node in document.RootElement.Member("results").Items())
            {
                var landed = node.Member("caseId").ValueKind == JsonValueKind.String
                    && node.Member("recorded").ValueKind == JsonValueKind.True;
                var name = node.Member("name");
                if (!landed
                    && name.ValueKind == JsonValueKind.String
                    && OutcomeOf(node.Member("outcome")) is { } outcome)
                {
                    var test = name.GetString()!;
                    unmatched.Add(new UnmatchedTest(test, IngestedResult.Normalize(test), outcome));
                }
            }

            return unmatched;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>By name, and an unknown one is dropped: a default would read it as a pass.</summary>
    private static IngestedOutcome? OutcomeOf(JsonElement stored) =>
        stored.ValueKind == JsonValueKind.String
        && Enum.GetValues<IngestedOutcome>().Where(outcome => outcome.ToString() == stored.GetString()).ToList() is [var known]
            ? known
            : null;
}
