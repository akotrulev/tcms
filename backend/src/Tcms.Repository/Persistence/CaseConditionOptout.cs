using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CaseConditionOptout.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// ONE case declining ONE inherited attachment (plan §6f). Keyed on suite_condition_id rather than on the library entry, so declining a rule at one suite leaves an identical rule attached elsewhere in force. A row lives exactly as long as its attachment hangs off the folder the case is FILED in: suite_condition.suite_id = test_case.suite_id holds for every row (V50, §192), because a move is the only act that decides which standing rules govern a case and CaseCloneService has answered a clone the same way since §129. A retired library entry does NOT end a row - the attachment still belongs to the folder, retirement is reversible, and no list shows the row while it lasts. Deleting the attachment does, by ON DELETE CASCADE.
/// </summary>
public sealed partial class CaseConditionOptout : ICompanyOwned
{
    private CaseConditionOptout()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid CaseId { get; private set; }

    public Guid SuiteConditionId { get; private set; }
}
