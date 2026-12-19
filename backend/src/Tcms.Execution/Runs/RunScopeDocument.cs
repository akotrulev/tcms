using System.Text.Json;
using System.Text.Json.Nodes;
using Tcms.Http.Contract;

namespace Tcms.Execution.Runs;

/// <summary>
/// <c>test_run.scope_request</c>, what a run was asked for — the Java <c>RunScopeDocument</c> and the parse half of
/// <c>RunScopeRequestView</c>. Normalised as the resolution normalised it; <c>planId</c> is left out when there is none.
/// </summary>
internal static class RunScopeDocument
{
    public static string Of(RunWriteBody request)
    {
        var document = new JsonObject();
        if (request.PlanId is { } planId)
        {
            document["planId"] = planId.ToString("D");
        }

        document["caseIds"] = Array(RunEdit.Ids(request.CaseIds).Select(id => id.ToString("D")));
        document["suiteIds"] = Array(RunEdit.Ids(request.SuiteIds).Select(id => id.ToString("D")));
        document["tags"] = Array(RunEdit.TagsOf(request));
        return document.ToJsonString();
    }

    /// <summary>Null for a run that recorded no request, and for a document that cannot be read.</summary>
    public static RunScopeRequest? Read(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return null;
        }

        try
        {
            var document = JsonSerializer.Deserialize<Stored>(stored, JsonSerializerOptions.Web);
            return document is null
                ? null
                : new RunScopeRequest(document.CaseIds ?? [], document.PlanId, document.SuiteIds ?? [], document.Tags ?? []);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonArray Array(IEnumerable<string> values) => [.. values.Select(value => JsonValue.Create(value))];

    private sealed record Stored(Guid? PlanId, IReadOnlyList<Guid>? CaseIds, IReadOnlyList<Guid>? SuiteIds, IReadOnlyList<string>? Tags);
}
