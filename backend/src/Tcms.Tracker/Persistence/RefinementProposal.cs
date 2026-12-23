using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RefinementProposal.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One filing of proposed criteria and tasks for one issue (plan 048). A row is added, never edited: a later round follows it.
/// </summary>
public sealed partial class RefinementProposal : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RefinementProposal()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// The issue being refined.
    /// </summary>
    public Guid IssueId { get; private set; }

    /// <summary>
    /// Which filing for this issue this is, from 1.
    /// </summary>
    public int Round { get; private set; }

    public string? Summary { get; private set; }

    /// <summary>
    /// The open questions, an array of strings.
    /// </summary>
    public string Questions { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    /// <summary>
    /// The token that filed it, or NULL for a signed-in person or a token since deleted.
    /// </summary>
    public Guid? CreatedTokenId { get; private set; }
}
