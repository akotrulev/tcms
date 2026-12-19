using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CaseCondition.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// Holds a live REFERENCE while authoring (so library edits propagate), and is resolved and snapshotted into test_case_version.snapshot at version-pin time (plan §6f).
/// </summary>
public sealed partial class CaseCondition : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private CaseCondition()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid CaseId { get; private set; }

    public string Kind { get; private set; }

    public int Position { get; private set; }

    public Guid? ConditionId { get; private set; }

    public string? InlineBody { get; private set; }

    public string? ParameterBindings { get; private set; }
}
