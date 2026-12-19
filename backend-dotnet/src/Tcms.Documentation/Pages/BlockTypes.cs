namespace Tcms.Documentation.Pages;

/// <summary><c>doc_block.block_type</c>, which is also the wire spelling — the Java <c>DocBlockType</c>.</summary>
internal static class BlockTypes
{
    public const string Heading = "heading";
    public const string Paragraph = "paragraph";
    public const string List = "list";
    public const string Code = "code";
    public const string Table = "table";
    public const string Image = "image";

    /// <summary>The stored spelling of a submitted type, without regard to case or surrounding space; null for anything else.</summary>
    public static string? Parse(string? submitted) => submitted?.Trim().ToLowerInvariant() switch
    {
        Heading => Heading,
        Paragraph => Paragraph,
        List => List,
        Code => Code,
        Table => Table,
        Image => Image,
        _ => null,
    };
}
