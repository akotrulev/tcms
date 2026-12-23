using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RunbookRunResult.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One test as one run ran it (plan 045). Replaced while the run is running.
/// </summary>
public sealed partial class RunbookRunResult : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RunbookRunResult()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid RunId { get; private set; }

    public Guid TestId { get; private set; }

    /// <summary>
    /// The text of the test that was run.
    /// </summary>
    public Guid RevisionId { get; private set; }

    public string Outcome { get; private set; }

    /// <summary>
    /// SCREEN or API_ONLY: what was looked at. Set exactly for PASSED and FAILED.
    /// </summary>
    public string? Checked { get; private set; }

    /// <summary>
    /// What was seen; for NOT_RUN, why.
    /// </summary>
    public string Observed { get; private set; }

    public DateTime RecordedAt { get; private set; }
}
