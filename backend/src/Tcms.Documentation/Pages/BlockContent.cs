using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tcms.Documentation.Pages;

/// <summary>
/// What <c>doc_block.content</c> holds — the Java <c>BlockContent</c>. The member names are read by the search trigger, the search
/// query and the attachment delete (<c>content ->> 'attachmentId'</c>); an absent member is not written.
/// </summary>
internal sealed record BlockContent(string Text, int? Level, IReadOnlyList<IReadOnlyList<string>>? Rows, Guid? AttachmentId)
{
    private static readonly JsonSerializerOptions Stored = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToColumn() => JsonSerializer.Serialize(this, Stored);

    /// <summary>
    /// The column after a rewrite to this content: <paramref name="column"/> itself when it already holds it. <c>jsonb</c> reads back
    /// re-spaced, so a plain string comparison would update every block on every save, and each update rebuilds the page's search vector.
    /// </summary>
    public string Over(string column)
    {
        var rewritten = ToColumn();
        return Read(column).ToColumn() == rewritten ? column : rewritten;
    }

    public static BlockContent Read(string column) =>
        JsonSerializer.Deserialize<BlockContent>(column, Stored)
        ?? throw new InvalidOperationException("doc_block.content holds a JSON null.");
}
