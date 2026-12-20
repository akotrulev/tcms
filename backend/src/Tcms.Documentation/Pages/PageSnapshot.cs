using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocBlockRow = Tcms.Documentation.Persistence.DocBlock;

namespace Tcms.Documentation.Pages;

/// <summary>
/// One version's content — the Java <c>PageVersions.Snapshot</c>: the title and the blocks in order. <c>rows</c> and
/// <c>attachmentId</c> are written only when present, so a paragraph's hash does not move when a block type gains a member.
/// </summary>
internal sealed record PageSnapshot(string Json, string Hash)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static PageSnapshot Of(string title, IEnumerable<DocBlockRow> blocks)
    {
        var content = new Page(title, [.. blocks.OrderBy(block => block.Position).Select(Entry)]);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(content, Options);
        return new PageSnapshot(
            Encoding.UTF8.GetString(bytes), Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private static Block Entry(DocBlockRow row)
    {
        var content = BlockContent.Read(row.Content);
        return new Block(row.Id, row.BlockType, content.Level, content.Text, content.Rows, content.AttachmentId);
    }

    private sealed record Page(string Title, IReadOnlyList<Block> Blocks);

    private sealed record Block(
        Guid Id,
        string BlockType,
        int? Level,
        string Text,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<IReadOnlyList<string>>? Rows,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? AttachmentId);
}
