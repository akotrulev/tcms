using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in PlanScopeItem.Behaviour.cs.
namespace Tcms.Execution.Persistence;

public sealed partial class PlanScopeItem : ICompanyOwned
{
    private PlanScopeItem()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid PlanId { get; private set; }

    public Guid? SuiteId { get; private set; }

    public Guid? CaseId { get; private set; }

    /// <summary>
    /// The sub-feature this line belongs to — &quot;Create an object&quot;, &quot;Edit&quot;, &quot;Navigation&quot;. NULL is the UNSECTIONED group, which is what every plan written before §97 holds. Plan-local: a section has no key, no lifecycle, no versions and no existence outside this plan, which is what makes it not a suite. Carried on the member rows rather than in a table of its own, so a section with no members is one row naming it with no target (see ck_plan_scope_target).
    /// </summary>
    public string? SectionName { get; private set; }

    /// <summary>
    /// Author order WITHIN the plan — the order the sections were arranged in, assigned by the server from the order submitted rather than trusted from the client. The scope itself is still a SET: PlanScope sorts the ids it hashes, because two folders listed in either order are one scope and a hash over insertion order moves without the plan changing.
    /// </summary>
    public int Ordinal { get; private set; }

    /// <summary>
    /// Matched against case_tag.tag exactly, the same arm suite_tag_rule uses (§97 D8) — so &quot;add by tag&quot; on a plan section and &quot;add by tag&quot; on a suite are the same act. UNIONED with the other arms, never intersected (V31 settles that), and there is no exclude arm anywhere in this product yet (M6, a recorded gap).
    /// </summary>
    public string? Tag { get; private set; }
}
