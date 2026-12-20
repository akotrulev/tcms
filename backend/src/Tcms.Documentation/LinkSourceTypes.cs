namespace Tcms.Documentation;

/// <summary><c>doc_link.source_type</c>, as <c>V1</c> spells it.</summary>
internal static class LinkSourceTypes
{
    public const string TestCase = "TEST_CASE";
    public const string Suite = "SUITE";
    public const string Issue = "ISSUE";

    /// <summary>Tolerant of case and whitespace; null for no word and for an unknown one.</summary>
    public static string? Parse(string? submitted) => submitted?.Trim().ToUpperInvariant() switch
    {
        TestCase => TestCase,
        Suite => Suite,
        Issue => Issue,
        _ => null,
    };
}
