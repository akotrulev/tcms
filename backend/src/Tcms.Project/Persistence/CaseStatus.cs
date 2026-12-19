using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CaseStatus.Behaviour.cs.
namespace Tcms.Project.Persistence;

/// <summary>
/// PROJECT-scoped execution statuses, seeded with the six defaults per project. Statuses and the condition library are project-scoped while Test Type / Level / Phase are company-scoped (plan §6d, §6f): two client products legitimately differ in login flow and status vocabulary, while &quot;what counts as a Performance test&quot; should not.
/// </summary>
public sealed partial class CaseStatus : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private CaseStatus()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid? ProjectId { get; private set; }

    public string Name { get; private set; }

    /// <summary>
    /// Lets reporting aggregate project-custom statuses without knowing their names.
    /// </summary>
    public string Kind { get; private set; }

    public string? Color { get; private set; }

    public bool IsFinal { get; private set; }

    public bool CountsAsPass { get; private set; }

    public int Position { get; private set; }
}
