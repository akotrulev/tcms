using Tcms.Documentation.Pages;
using DocBlockRow = Tcms.Documentation.Persistence.DocBlock;

namespace Tcms.Documentation.UnitTests.Pages;

/// <summary>Submitted pages and stored blocks for the content rules. <c>Guid.NewGuid</c> is banned, so ids are numbered.</summary>
internal static class PageBodies
{
    public static Guid Id(int number) => new($"00000000-0000-7000-8000-{number:D12}");

    public static DocBlockBody Block(string? type = "paragraph", string? text = "Body", Guid? id = null, int? level = null) =>
        new(id, type, level, text, Rows: null, AttachmentId: null);

    public static DocBlockBody Table(params IReadOnlyList<string?>?[] rows) => Block("table", "Limits") with { Rows = rows };

    public static DocPageBody Page(params DocBlockBody?[] blocks) => new("Refunds", ParentId: null, blocks);

    public static DocBlockRow Stored(int number, int position = 0, string text = "Body") =>
        DocBlockRow.Create(
            Id(number), Id(900), Id(800), position, "paragraph", new BlockContent(text, Level: null, Rows: null, AttachmentId: null).ToColumn());

    public static IReadOnlyList<string> FieldsOf(PageCheck check) =>
        check is PageCheck.Invalid invalid ? [.. invalid.Errors.Keys] : [];
}
