using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TestCaseVersion.Behaviour.cs.
namespace Tcms.Repository.Persistence;

public sealed partial class TestCaseVersion : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TestCaseVersion()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid CaseId { get; private set; }

    public int VersionNo { get; private set; }

    /// <summary>
    /// FULL snapshot including RESOLVED steps, conditions and classification. Not a delta: reconstruction is O(1) and corruption stays local (plan §6j).
    /// </summary>
    public string Snapshot { get; private set; }

    /// <summary>
    /// A save whose hash is unchanged writes no version.
    /// </summary>
    public string ContentHash { get; private set; }

    public string? ChangeComment { get; private set; }

    /// <summary>
    /// Set when referenced by a run, an approval, or a generated report. Pinned versions are permanently exempt from any retention policy.
    /// </summary>
    public bool Pinned { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}
