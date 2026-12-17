using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in SuiteCondition.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// Standing conditions attached to a suite. FLAT since V33 (§98): there is no walk and no path, because there is no parent. Inherited by the cases FILED in the suite (test_case.suite_id) and by those alone — not by the cases added (suite_case) nor by those a tag rule matches (suite_tag_rule); see CaseConditions.ancestry for why widening it is a decision rather than a consequence of flattening. Resolution order per kind (plan §6f): these attachments first, then the case own case_condition rows, deduped by condition_id with the first occurrence winning. A case_condition_optout row declines ONE attachment for ONE case, which is why the decline is keyed on suite_condition.id and not on condition_id.
/// </summary>
public sealed partial class SuiteCondition : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private SuiteCondition()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid SuiteId { get; private set; }

    public string Kind { get; private set; }

    public int Position { get; private set; }

    public Guid? ConditionId { get; private set; }

    public string? InlineBody { get; private set; }

    public string? ParameterBindings { get; private set; }
}
