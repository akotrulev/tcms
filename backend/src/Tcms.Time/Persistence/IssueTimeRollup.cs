using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueTimeRollup.Behaviour.cs.
namespace Tcms.Time.Persistence;

/// <summary>
/// time&apos;s own projection of hours per issue. ONE WRITER — time.RollupService. Maintained SYNCHRONOUSLY inside the log/approve transaction rather than through the outbox (016 D-h): this module owns both sides, so there is no boundary to cross, and the outbox has a delivery floor around a minute while the story panel must be right the moment Approve is clicked.
/// </summary>
public sealed partial class IssueTimeRollup : ICompanyOwned
{
    private IssueTimeRollup()
    {
    }

    public Guid IssueId { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public decimal ApprovedHours { get; private set; }

    public decimal PendingHours { get; private set; }

    public DateTime UpdatedAt { get; private set; }
}
