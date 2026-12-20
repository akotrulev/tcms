using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Configuration.Behaviour.cs.
namespace Tcms.Execution.Persistence;

public sealed partial class Configuration : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Configuration()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; }

    public string Attributes { get; private set; }

    /// <summary>
    /// Every project is seeded with a &quot;Default&quot; configuration. Runs without an explicit environment point at it rather than carrying NULL, which keeps configuration_id NOT NULL throughout the rollup read models — suite_run_summary and plan_snapshot key on it, and a nullable PK column is not expressible. Removes null-handling from every aggregate query.
    /// </summary>
    public bool IsDefault { get; private set; }
}
