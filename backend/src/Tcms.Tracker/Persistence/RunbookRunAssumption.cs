using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RunbookRunAssumption.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// Something a run assumed to carry on, waiting for a person to confirm it (plan 045).
/// </summary>
public sealed partial class RunbookRunAssumption : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RunbookRunAssumption()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid RunId { get; private set; }

    /// <summary>
    /// The issue whose sheet question it answers, or NULL.
    /// </summary>
    public Guid? IssueId { get; private set; }

    public string Question { get; private set; }

    public string Assumed { get; private set; }

    /// <summary>
    /// What the tester told the assistant.
    /// </summary>
    public string? Answer { get; private set; }

    public Guid? ConfirmedBy { get; private set; }

    public DateTime? ConfirmedAt { get; private set; }

    /// <summary>
    /// The person&apos;s ruling when it differs from what was assumed.
    /// </summary>
    public string? Correction { get; private set; }
}
