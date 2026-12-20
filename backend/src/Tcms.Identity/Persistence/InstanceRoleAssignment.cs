// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in InstanceRoleAssignment.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// SYSTEM-scope grants (Instance Admin). A deliberate instance-level table (ERD §0.1 exception list): no company_id, no RLS.  WHY A SEPARATE TABLE, and not company_id IS NULL on role_assignment: the RLS policy is   company_id = current_setting(&apos;app.current_company&apos;, true)::uuid, and NULL = anything is   never true — so a SYSTEM grant modelled as a NULL company_id is invisible in EVERY company   context, permanently. Instance Admin then resolves to zero permissions, which reads as an   authorization bug rather than a schema one, and the tempting repair is BYPASSRLS on the app   role, destroying isolation for all 56 protected tables. Widening this one policy to allow   NULLs is not the fix either: a context-less query would then return rows, breaking the   &quot;unset GUC yields zero rows&quot; invariant (ERD §0.1). Measured, not reasoned — see   docs/audits/2026-07-30-v1-schema-first-execution.md.  The split also removes the last nullable company_id under RLS, so the schema test rule   &quot;company_id NOT NULL on every non-exception table&quot; holds with no special case.
/// </summary>
public sealed partial class InstanceRoleAssignment
{
    private InstanceRoleAssignment()
    {
    }

    public Guid Id { get; private set; }

    public Guid RoleId { get; private set; }

    /// <summary>
    /// Users only — deliberately no team_id. A team is company-owned, so granting instance-wide power to a company-scoped team would let a client-owned entity confer operator rights: an escalation path, and one whose membership the client controls. Instance Admin is granted per person by the operator (plan §6s).
    /// </summary>
    public Guid UserId { get; private set; }

    public Guid? GrantedBy { get; private set; }

    public DateTime GrantedAt { get; private set; }
}
