using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ClassificationDimension.Behaviour.cs.
namespace Tcms.Project.Persistence;

public sealed partial class ClassificationDimension : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ClassificationDimension()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// NULL = COMPANY-level dimension, shared across that company&apos;s projects. Test Type / Level / Phase are seeded company-level and locked so reporting is comparable across a client&apos;s projects; Area and Audience are per-project. Company-level rather than instance-level is the multi-company correction: each client gets its own COPY of the seeded vocabulary, because one client renaming &quot;Compatibility&quot; must not rename it for another. Cross-company reporting is a non-goal, so nothing is lost.
    /// </summary>
    public Guid? ProjectId { get; private set; }

    public string Key { get; private set; }

    public string Name { get; private set; }

    public string Cardinality { get; private set; }

    public bool Controlled { get; private set; }

    public bool Hierarchical { get; private set; }

    public bool Locked { get; private set; }

    public int Position { get; private set; }

    /// <summary>
    /// What the dimension classifies: CASE, ISSUE or BOTH (plan 040).
    /// </summary>
    public string AppliesTo { get; private set; }
}
