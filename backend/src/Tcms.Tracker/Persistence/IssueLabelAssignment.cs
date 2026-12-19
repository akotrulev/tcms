using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueLabelAssignment.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// Labels on an issue. Putting one on is an issue edit rather than board configuration, which is why it needs no permission of its own.
/// </summary>
public sealed partial class IssueLabelAssignment : ICompanyOwned
{
    private IssueLabelAssignment()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid IssueId { get; private set; }

    public Guid LabelId { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
