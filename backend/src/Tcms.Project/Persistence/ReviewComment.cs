using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReviewComment.Behaviour.cs.
namespace Tcms.Project.Persistence;

public sealed partial class ReviewComment : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReviewComment()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ReviewId { get; private set; }

    /// <summary>
    /// The thread root this is a reply to, or NULL when this IS a root. Exactly one level deep — `ReviewCommentEdit` refuses a reply to a reply, because a thread with no bottom has no rendering and §6g asks for threads, not for a tree.
    /// </summary>
    public Guid? ParentId { get; private set; }

    public string? AnchorType { get; private set; }

    public Guid? AnchorId { get; private set; }

    public string Body { get; private set; }

    public DateTime? ResolvedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    /// <summary>
    /// Who marked the thread dealt with (V24). Null while it is open, and null on a resolved thread whose account has since been offboarded — the resolution stands either way.
    /// </summary>
    public Guid? ResolvedBy { get; private set; }
}
