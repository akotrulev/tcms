using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in SuiteVersion.Behaviour.cs.
namespace Tcms.Repository.Persistence;

public sealed partial class SuiteVersion : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private SuiteVersion()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid SuiteId { get; private set; }

    public int VersionNo { get; private set; }

    /// <summary>
    /// A suite version captures COMPOSITION (member cases, order, nesting) — explicitly NOT the content of its cases, which version independently. Otherwise every case edit bumps every ancestor suite (plan §6j).
    /// </summary>
    public string Snapshot { get; private set; }

    public string ContentHash { get; private set; }

    public string? ChangeComment { get; private set; }

    public bool Pinned { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}
