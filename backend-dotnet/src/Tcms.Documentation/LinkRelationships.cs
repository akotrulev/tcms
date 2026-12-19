namespace Tcms.Documentation;

/// <summary><c>doc_link.relationship</c>, as <c>V1</c> spells it. Only <see cref="Verifies"/> is counted as coverage.</summary>
internal static class LinkRelationships
{
    public const string Verifies = "VERIFIES";
    public const string DerivedFrom = "DERIVED_FROM";
    public const string References = "REFERENCES";

    /// <summary>The refusal of a word outside the three, or of none where one is required.</summary>
    public const string Choose = "Choose a relationship: VERIFIES, DERIVED_FROM or REFERENCES.";

    /// <summary>Tolerant of case and whitespace; null for no word and for an unknown one.</summary>
    public static string? Parse(string? submitted) => submitted?.Trim().ToUpperInvariant() switch
    {
        Verifies => Verifies,
        DerivedFrom => DerivedFrom,
        References => References,
        _ => null,
    };
}
