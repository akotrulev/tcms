namespace Tcms.Documentation.Persistence;

/// <remarks>The id is issued once and never changes: links target it, so an edit rewrites the row in place.</remarks>
public sealed partial class DocBlock
{
    public static DocBlock Create(Guid id, Guid companyId, Guid pageId, int position, string blockType, string content) =>
        new() { Id = id, CompanyId = companyId, PageId = pageId, Position = position, BlockType = blockType, Content = content };

    public void Rewrite(int position, string blockType, string content)
    {
        Position = position;
        BlockType = blockType;
        Content = content;
    }
}
