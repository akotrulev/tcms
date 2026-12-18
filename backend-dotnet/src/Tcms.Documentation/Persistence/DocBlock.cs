using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in DocBlock.Behaviour.cs.
namespace Tcms.Documentation.Persistence;

public sealed partial class DocBlock : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private DocBlock()
    {
    }
#pragma warning restore CS8618

    /// <summary>
    /// IMMUTABLE, generated at creation, NEVER derived from content. Links target (page_id, block_id), so renaming a heading or reordering sections never silently breaks traceability. Heading-text anchors break quietly, which is worse than breaking loudly (plan §6i/§6m).
    /// </summary>
    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid PageId { get; private set; }

    public int Position { get; private set; }

    public string BlockType { get; private set; }

    public string Content { get; private set; }

    /// <summary>
    /// Human-readable URL convenience ONLY. Never the stored link target.
    /// </summary>
    public string? AnchorSlug { get; private set; }
}
