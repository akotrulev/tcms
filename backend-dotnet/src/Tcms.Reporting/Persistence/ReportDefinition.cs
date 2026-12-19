using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReportDefinition.Behaviour.cs.
namespace Tcms.Reporting.Persistence;

public sealed partial class ReportDefinition : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReportDefinition()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Type { get; private set; }

    public string Name { get; private set; }

    /// <summary>
    /// Includes the AGGREGATION POLICY (latest / latest-per-config / worst / best / all). Two teams reading &quot;94% pass&quot; otherwise mean entirely different things (plan §6e).
    /// </summary>
    public string Parameters { get; private set; }

    public string? ScheduleCron { get; private set; }

    public Guid? OwnerId { get; private set; }

    public Guid? SharedWithTeamId { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
