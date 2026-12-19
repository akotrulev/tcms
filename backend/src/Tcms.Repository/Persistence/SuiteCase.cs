using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in SuiteCase.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// A case added to a suite INDIVIDUALLY (V31) — the second arm of suite membership, beside test_case.suite_id (filed) and suite_tag_rule (matched). A set, not a list: there is no position column, because a resolved collection is ordered by the case&apos;s own key and not by the order somebody added things to it.
/// </summary>
public sealed partial class SuiteCase : ICompanyOwned
{
    private SuiteCase()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid SuiteId { get; private set; }

    public Guid CaseId { get; private set; }

    public DateTime AddedAt { get; private set; }

    /// <summary>
    /// Nullable like every other actor column since §66 — an offboarded account does not un-add a case.
    /// </summary>
    public Guid? AddedBy { get; private set; }
}
