using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in StepOutcome.Behaviour.cs.
namespace Tcms.Execution.Persistence;

public sealed partial class StepOutcome : ICompanyOwned
{
    private StepOutcome()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ExecutionId { get; private set; }

    public Guid StepId { get; private set; }

    public Guid? StatusId { get; private set; }

    public string? Comment { get; private set; }

    public long LockVersion { get; private set; }
}
