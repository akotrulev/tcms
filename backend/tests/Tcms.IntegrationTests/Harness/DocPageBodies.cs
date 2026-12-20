namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The documentation request bodies, member by member (plan 029 Q1), as the Java tests wrote them: a member left out is absent and a
/// <c>null</c> file id is an explicit <c>null</c>, which the generated inputs cannot say.
/// </summary>
public static class DocPageBodies
{
    public static CaseBody Page(string title) => new CaseBody().With("title", title);

    public static CaseBody ChildPage(string title, Guid parentId) => Page(title).With("parentId", parentId);

    /// <summary>A page with exactly these blocks; none is an explicit empty array.</summary>
    public static CaseBody WithBlocks(string title, params CaseBody[] blocks) => Page(title).With("blocks", blocks);

    public static CaseBody Heading(Guid? id, int level, string text) => Block(id, "heading", text).With("level", level);

    public static CaseBody Paragraph(Guid? id, string text) => Block(id, "paragraph", text);

    public static CaseBody Bullet(Guid? id, int level, string text) => Block(id, "list", text).With("level", level);

    /// <summary>A block of any type, one the server knows or not, with no <c>level</c>.</summary>
    public static CaseBody Block(Guid? id, string type, string text)
    {
        var block = new CaseBody();
        return (id is null ? block : block.With("id", id)).With("blockType", type).With("text", text);
    }

    /// <summary>A <c>table</c> block: the caption goes on <c>text</c>.</summary>
    public static CaseBody Table(Guid? id, string caption, params string[][] rows) => Block(id, "table", caption).With("rows", rows);

    /// <summary>An <c>image</c> block: <c>text</c> is the alt text, and a null file is sent as JSON <c>null</c>.</summary>
    public static CaseBody Image(Guid? id, string alt, Guid? attachmentId) => Block(id, "image", alt).With("attachmentId", attachmentId);

    /// <summary>A page as somebody writes one before a plan adopts it: a heading and three bullets at three depths.</summary>
    public static CaseBody Specification() =>
        WithBlocks(
            "Release 24.1 — requirements",
            Heading(null, 1, "Business requirements"),
            Bullet(null, 1, "A capability the product offers."),
            Bullet(null, 2, "A variation of the capability above."),
            Bullet(null, 3, "A specific condition within that variation."));

    public static CaseBody Status(string status) => new CaseBody().With("status", status);

    public static CaseBody CaseLink(Guid caseId) => new CaseBody().With("sourceType", "TEST_CASE").With("sourceId", caseId);

    public static CaseBody Relationship(string relationship) => new CaseBody().With("relationship", relationship);

    public static CaseBody PlanDocument(Guid pageId) => new CaseBody().With("pageId", pageId);
}
