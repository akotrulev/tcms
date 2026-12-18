using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Evidence.Behaviour.cs.
namespace Tcms.Execution.Persistence;

public sealed partial class Evidence : ICompanyOwned
{
    private Evidence()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ExecutionId { get; private set; }

    /// <summary>
    /// Nullable — evidence attaches at either execution or step level. Immutable once the run closes.
    /// </summary>
    public Guid? StepResultId { get; private set; }

    public Guid AttachmentId { get; private set; }

    public string? Caption { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}
