using DefinitionRow = Tcms.Reporting.Persistence.ReportDefinition;

namespace Tcms.Reporting;

/// <summary>
/// What a report request is refused for while the client is still there — the Java <c>ReportJobService.validate</c>. All of it
/// at once, since the faults are independent. A report's own parameters (a run that names nothing) are the computation's to
/// refuse, inside the job.
/// </summary>
internal static class ReportJobRules
{
    /// <summary>The format <paramref name="requested"/> names, ignoring case, or null. Never a number: only a name.</summary>
    public static ReportFormat? ParseFormat(string? requested)
    {
        var name = requested?.Trim();
        foreach (var format in Enum.GetValues<ReportFormat>())
        {
            if (string.Equals(format.ToString(), name, StringComparison.OrdinalIgnoreCase))
            {
                return format;
            }
        }

        return null;
    }

    /// <param name="types">The report types this server has.</param>
    /// <param name="renderers">The formats it can write.</param>
    /// <param name="definitionId">The saved report the request names, or null.</param>
    /// <param name="definition">That report, when it is the caller's in this project; else null.</param>
    /// <param name="type">The request's type, as sent.</param>
    /// <param name="format">The request's format, as sent.</param>
    /// <param name="parameters">The request's parameters as raw JSON text, or null when absent.</param>
    /// <returns>Field name to sentences; empty when the job may be queued.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Refusals(
        ReportTypes types,
        ReportRenderers renderers,
        Guid? definitionId,
        DefinitionRow? definition,
        string? type,
        string? format,
        string? parameters)
    {
        var errors = new OrderedDictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (definitionId is not null && definition is null)
        {
            errors["definitionId"] = ["You have no saved report with that id in this project."];
        }
        else if (definition is not null && !string.IsNullOrWhiteSpace(type) && type.Trim() != definition.Type)
        {
            errors["type"] =
            [
                $"This saved report is a '{definition.Type}'. Ask for that, or leave 'type' out and let the saved report say.",
            ];
        }
        else if (types.Refusal(definition is null ? type : definition.Type) is { } refused)
        {
            // A saved report outlives the release it was saved in, so its type is checked here as well.
            errors["type"] = [refused];
        }

        if (FormatRefusal(renderers, format) is { } unrenderable)
        {
            errors["format"] = [unrenderable];
        }

        if (!string.IsNullOrWhiteSpace(parameters))
        {
            try
            {
                ReportParameters.Parse(parameters);
            }
            catch (ArgumentException malformed) when (ReportRefusal.IsRefusal(malformed))
            {
                errors["parameters"] = [malformed.Message];
            }
        }

        return errors;
    }

    private static string? FormatRefusal(ReportRenderers renderers, string? format)
    {
        var supported = string.Join(", ", renderers.Supported);
        if (string.IsNullOrWhiteSpace(format))
        {
            return $"Say which format to render. This server can produce: {supported}.";
        }

        return ParseFormat(format) switch
        {
            null => $"This server cannot render '{format}'. It can produce: {supported}.",
            { } parsed when renderers.Supports(parsed) => null,
            // The one a client is most likely to ask for, and the one an operator could change.
            ReportFormat.PDF => $"PDF rendering is not installed on this server. It can produce: {supported}.",
            { } parsed => $"This server cannot render {parsed}. It can produce: {supported}.",
        };
    }
}
