using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in SuiteTagRule.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// The tags a suite claims (V31) — the third arm of membership. UNIONED, never intersected: a suite with rules `smoke` and `payments` holds every case carrying EITHER. Intersection is the other defensible reading and it is not this one, because a two-tag suite that silently holds nothing is indistinguishable from an empty project. AND-ing tags is a saved filter on the case grid, which the URL already expresses.
/// </summary>
public sealed partial class SuiteTagRule : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private SuiteTagRule()
    {
    }
#pragma warning restore CS8618

    public Guid CompanyId { get; private set; }

    public Guid SuiteId { get; private set; }

    /// <summary>
    /// Matched against case_tag.tag exactly — same case, same spelling. NOT case_automation_tag: those are the selection tags a CI runner filters on (§6c), and merging the two would make &quot;run the smoke suite&quot; and &quot;cases the release manager flagged&quot; the same query.
    /// </summary>
    public string Tag { get; private set; }
}
