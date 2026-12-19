using System.Text.Json;

namespace Tcms.Reporting;

/// <summary>What a saved report may be — the Java <c>ReportDefinitionService.validate</c>. Refusals are collected, not short-circuited.</summary>
internal static class ReportDefinitionRules
{
    /// <summary>
    /// The text stored for a body's <c>parameters</c>. They are checked for being a JSON object and for nothing else: a definition
    /// outlives the release it was saved in, and the generate it feeds refuses a selection the report cannot use.
    /// </summary>
    public static string ParametersText(ReportDefinitionBody body) =>
        body.Parameters.ValueKind == JsonValueKind.Undefined ? "{}" : body.Parameters.GetRawText();

    /// <summary>Field name to messages; empty when the body can be saved.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Refusals(ReportTypes types, ReportDefinitionBody body)
    {
        var errors = new OrderedDictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (types.Refusal(body.Type) is { } unusable)
        {
            errors["type"] = [unusable];
        }

        if (string.IsNullOrWhiteSpace(body.Name))
        {
            errors["name"] = ["Give this saved report a name."];
        }

        try
        {
            ReportParameters.Parse(ParametersText(body));
        }
        catch (ArgumentException refused)
        {
            errors["parameters"] = [refused.Message];
        }

        return errors;
    }
}
