using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Team.Behaviour.cs.
namespace Tcms.Identity.Persistence;

public sealed partial class Team : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Team()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// Org-chart structure ONLY. Permissions never cascade through this edge (plan §6b/§6k). Cycle prevention is enforced in the service layer and by trigger.
    /// </summary>
    public Guid? ParentTeamId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
