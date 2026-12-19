using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TeamMembership.Behaviour.cs.
namespace Tcms.Identity.Persistence;

public sealed partial class TeamMembership : ICompanyOwned
{
    private TeamMembership()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid TeamId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>
    /// Team Lead (manages membership, default reviewer) — distinct from the Test Lead ROLE (plan §6b).
    /// </summary>
    public bool IsLead { get; private set; }

    public DateTime JoinedAt { get; private set; }
}
