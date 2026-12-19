using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RoleAssignment.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// COMPANY- and PROJECT-scope grants. SYSTEM-scope grants live in instance_role_assignment — see the comment there for why they are a separate table rather than a NULL company_id here. The two tables together are the ONLY source of any capability (plan §6b). Effective permissions:  0  unless the user has an ACTIVE company_membership for project.company_id  &lt;- gate, not a term  U  roles granted directly to the user on the project  U  roles granted to any team the user belongs to, on the project  U  roles granted to the user or their teams on project.company_id  (COMPANY scope)  U  roles granted to the user at SYSTEM scope                    &lt;- instance_role_assignmentCached per (company_id, user_id, project_id) — the company id MUST be in the cache key. Invalidated on any write to role_assignment, instance_role_assignment, team_membership, role_permission or company_membership, and on a company switch. No explicit deny in the model.
/// </summary>
public sealed partial class RoleAssignment : ICompanyOwned
{
    private RoleAssignment()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>
    /// NOT NULL, like every other company-owned table — no special case for the schema test. project_id NULL =&gt; COMPANY scope, which covers EVERY project in that company, present and future: that is what makes Company Admin work, and why nothing else should be granted at that scope casually.
    /// </summary>
    public Guid CompanyId { get; private set; }

    public Guid RoleId { get; private set; }

    public Guid? UserId { get; private set; }

    public Guid? TeamId { get; private set; }

    /// <summary>
    /// Non-null =&gt; PROJECT scope. A project grant always names its company via company_id. Company membership alone conveys NO project visibility: a regular user sees only the projects they hold a grant on — not the company&apos;s project list, names, or counts.
    /// </summary>
    public Guid? ProjectId { get; private set; }

    public Guid? GrantedBy { get; private set; }

    public DateTime GrantedAt { get; private set; }
}
