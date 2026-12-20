using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>What a saved-report call produced, mapped to a status once by <see cref="ReportDefinitionEndpoints"/>.</summary>
internal abstract record DefinitionOutcome
{
    private DefinitionOutcome()
    {
    }

    /// <summary>An unreachable project, or an id that names no definition of this caller's in it.</summary>
    internal sealed record NotFound : DefinitionOutcome;

    /// <summary>The caller sees the project and lacks <c>project:contribute</c>.</summary>
    internal sealed record Forbidden : DefinitionOutcome;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : DefinitionOutcome;

    internal sealed record Listed(IReadOnlyList<ReportDefinition> Views) : DefinitionOutcome;

    internal sealed record Saved(ReportDefinition View) : DefinitionOutcome;

    internal sealed record Deleted : DefinitionOutcome;
}
