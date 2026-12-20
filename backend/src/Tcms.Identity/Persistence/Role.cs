// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Role.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// Seeded built-ins only: Instance Admin (SYSTEM); Company Admin, Company Member, Account Manager and Finance (COMPANY); Manager, Member, Agent and Automation Service (PROJECT). Company Member is the company:read baseline every member holds and is deliberately invisible on the wire — see V15 and handoff §43. See docs/specs/2026-07-30-tcms-roles-permissions-naming.md, authoritative for the grants.
/// </summary>
public sealed partial class Role
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Role()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public string Scope { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public bool BuiltIn { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>
    /// Whether POST /role-assignments may grant this role to a person or a team. False for three rows: Company Member (V15 — a consequence of membership, never a decision about a person), Agent (V40) and Automation Service (V41), both of which are capability ceilings a credential carries rather than roles a person holds.   IT ANSWERS ONE QUESTION OF FOUR. It is not &quot;hidden&quot; — Agent and Automation Service are both assignable = false and both ARE returned by GET /roles, because the token-issue form is the only place either is chosen. It is not &quot;not issuable&quot; — both are issuable, which is what they exist for. And SINCE V41 IT IS NOT &quot;not revocable&quot;: revoking is refused only for the membership baseline, whose removal takes away a colleague&apos;s sight of the company, and an Automation Service grant made before V41 must stay revocable or it can never be cleaned up. See V41 §1 and V40 §2 before wiring this column into a fifth site.
    /// </summary>
    public bool Assignable { get; private set; }
}
