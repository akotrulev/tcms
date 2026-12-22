using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueDependency.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One issue needing another (plan 042): a row is added or removed, never edited. A soft-deleted issue keeps its rows and the reads hide them.
/// </summary>
public sealed partial class IssueDependency : ICompanyOwned
{
    private IssueDependency()
    {
    }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// The issue that needs the other.
    /// </summary>
    public Guid IssueId { get; private set; }

    /// <summary>
    /// The issue it needs.
    /// </summary>
    public Guid NeedsIssueId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }
}
