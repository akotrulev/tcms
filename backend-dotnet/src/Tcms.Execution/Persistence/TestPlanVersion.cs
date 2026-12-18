using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TestPlanVersion.Behaviour.cs.
namespace Tcms.Execution.Persistence;

public sealed partial class TestPlanVersion : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TestPlanVersion()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid PlanId { get; private set; }

    public int VersionNo { get; private set; }

    /// <summary>
    /// A plan version captures its SCOPE. Gives the as-executed membership needed by history (plan §6p).
    /// </summary>
    public string Snapshot { get; private set; }

    public string ContentHash { get; private set; }

    public string? ChangeComment { get; private set; }

    public bool Pinned { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}
