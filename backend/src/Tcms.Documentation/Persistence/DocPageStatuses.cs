namespace Tcms.Documentation.Persistence;

/// <summary><c>doc_page.status</c>, as <c>V1</c>'s <c>CHECK</c> spells it.</summary>
internal static class DocPageStatuses
{
    public const string Draft = "DRAFT";
    public const string Published = "PUBLISHED";
    public const string Archived = "ARCHIVED";

    /// <summary>The stored spelling of a submitted status, without regard to case or surrounding space; null for anything else.</summary>
    public static string? Parse(string? submitted) => submitted?.Trim().ToUpperInvariant() switch
    {
        Draft => Draft,
        Published => Published,
        Archived => Archived,
        _ => null,
    };
}
