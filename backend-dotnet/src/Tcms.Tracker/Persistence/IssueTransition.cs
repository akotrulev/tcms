using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueTransition.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// The legal moves. AN ALLOW-LIST, NOT A DENY-LIST: a pair that is not here is refused, so a status added to a workflow reaches nothing until somebody says where it goes. Story H5 — &quot;only the moves the project workflow allows are offered&quot;, and a forbidden drop on the board is refused with the reason rather than snapping back in silence.
/// </summary>
public sealed partial class IssueTransition : ICompanyOwned
{
    private IssueTransition()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid FromStatusId { get; private set; }

    public Guid ToStatusId { get; private set; }
}
