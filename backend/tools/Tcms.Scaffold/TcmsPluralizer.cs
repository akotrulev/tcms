using Humanizer;
using Microsoft.EntityFrameworkCore.Design;

namespace Tcms.Scaffold;

/// <summary>
/// EF's own naming (Humanizer, as its default pluralizer), except where the Java entity's name differs from
/// the singular of its table (plan 025 D29): the scaffolded class keeps the Java name, and so does its file,
/// which EF names from the entity type.
/// </summary>
internal sealed class TcmsPluralizer : IPluralizer
{
    /// <summary>EF's candidate entity name (the PascalCase table name) → the Java entity's name.</summary>
    private static readonly IReadOnlyDictionary<string, string> JavaNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["DerivedItemAnnotation"] = "CardAnnotation",
        ["IssueLink"] = "VerificationLink",
        ["Outbox"] = "OutboxEntry",
        ["ProjectRepository"] = "ProjectRepo",
        ["ProjectSettings"] = "ProjectSettings",
        ["StepResult"] = "StepOutcome",
    };

    public string Pluralize(string identifier) => identifier.Pluralize(inputIsKnownToBeSingular: false);

    public string Singularize(string identifier) =>
        JavaNames.TryGetValue(identifier, out var javaName) ? javaName : identifier.Singularize(inputIsKnownToBePlural: false);
}
