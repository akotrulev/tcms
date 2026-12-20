using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in AutomationKeyMapping.Behaviour.cs.
namespace Tcms.Execution.Persistence;

/// <summary>
/// Learned mapping. Once a human confirms &quot;this test name means this case&quot;, the mapping survives renames of everything except the test itself (plan §6c).
/// </summary>
public sealed partial class AutomationKeyMapping : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private AutomationKeyMapping()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string NormalizedTestName { get; private set; }

    public Guid CaseId { get; private set; }

    public Guid? ConfirmedBy { get; private set; }

    public DateTime ConfirmedAt { get; private set; }
}
