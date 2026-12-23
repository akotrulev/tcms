using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueCaseSuggestion.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// An existing test case put forward for an issue (plan 047), decided once. A rejected row stays: it is why the case is not suggested for that issue again.
/// </summary>
public sealed partial class IssueCaseSuggestion : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IssueCaseSuggestion()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid IssueId { get; private set; }

    /// <summary>
    /// The suggested test case. No foreign key, as issue_link.target_id has none: a deleted case leaves the row, and the reads hide it.
    /// </summary>
    public Guid CaseId { get; private set; }

    /// <summary>
    /// Which behaviour of the issue the case checks.
    /// </summary>
    public string Reason { get; private set; }

    public string Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>
    /// Who the suggestion was filed as; the owner of the token when one filed it.
    /// </summary>
    public Guid CreatedBy { get; private set; }

    /// <summary>
    /// Which credential filed it, or NULL for a signed-in person. Revoking a token keeps what it filed.
    /// </summary>
    public Guid? CreatedTokenId { get; private set; }

    public DateTime? DecidedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }
}
