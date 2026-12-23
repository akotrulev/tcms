using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RefinementItem.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One proposed acceptance criterion or child issue (plan 048). It waits until a person accepts or rejects it, or a later round replaces it.
/// </summary>
public sealed partial class RefinementItem : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RefinementItem()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProposalId { get; private set; }

    /// <summary>
    /// The issue being refined, the same as its proposal&apos;s.
    /// </summary>
    public Guid IssueId { get; private set; }

    public string Kind { get; private set; }

    /// <summary>
    /// The order within its round.
    /// </summary>
    public int Position { get; private set; }

    /// <summary>
    /// The criterion&apos;s text, or the proposed issue&apos;s title.
    /// </summary>
    public string Title { get; private set; }

    public string? Description { get; private set; }

    /// <summary>
    /// The proposed issue&apos;s type; NULL for a criterion.
    /// </summary>
    public Guid? TypeId { get; private set; }

    /// <summary>
    /// The proposed issue&apos;s stack, or NULL.
    /// </summary>
    public Guid? StackId { get; private set; }

    /// <summary>
    /// The proposed issue&apos;s acceptance criteria, an array of strings.
    /// </summary>
    public string Criteria { get; private set; }

    /// <summary>
    /// What the proposed issue needs: an array of {itemId} or {issueKey}.
    /// </summary>
    public string Needs { get; private set; }

    public string Status { get; private set; }

    /// <summary>
    /// A person changed it as they accepted it.
    /// </summary>
    public bool Edited { get; private set; }

    /// <summary>
    /// The issue accepting it created, or NULL.
    /// </summary>
    public Guid? CreatedIssueId { get; private set; }

    public DateTime? DecidedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }
}
