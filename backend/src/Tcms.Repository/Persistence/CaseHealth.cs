using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CaseHealth.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// Signals are DERIVED, never authored — no UI writes here, so they self-heal when the underlying condition is fixed. No &quot;mark as not-stale&quot; button exists to lie with (plan §6o).
/// </summary>
public sealed partial class CaseHealth : ICompanyOwned
{
    private CaseHealth()
    {
    }

    public Guid CaseId { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public bool OutdatedSpecChanged { get; private set; }

    public bool StaleApproval { get; private set; }

    public bool ConditionDrift { get; private set; }

    /// <summary>
    /// A case marked AUTOMATED whose newest INGESTED result is older than the window (plan §6c). Requires a previous ingested result: &quot;stopped reporting&quot; presupposes started, and §6c makes automationKey optional precisely so a case can be marked AUTOMATED before its automation exists — so a predicate of &quot;no result in N days&quot; would fire on every case in a project the day somebody began declaring intent. A case with no results at all is NEVER_EXECUTED.
    /// </summary>
    public bool StaleAutomation { get; private set; }

    public bool NeverExecuted { get; private set; }

    public bool LongUnexecuted { get; private set; }

    public bool Unlinked { get; private set; }

    public bool FailingRepeatedly { get; private set; }

    public bool Orphaned { get; private set; }

    public bool Incomplete { get; private set; }

    public DateTime ComputedAt { get; private set; }

    /// <summary>
    /// A case NOT marked AUTOMATED that has taken a result from an ingested run inside the stale-automation window (plan §6c). The mirror of stale_automation: that one is a result the team believes it is getting and is not, this one is a result arriving that no coverage number counts. Both are derived from one fact — the newest ingested result — on opposite sides of one cutoff, so a case can never raise both.
    /// </summary>
    public bool UndeclaredAutomation { get; private set; }

    /// <summary>
    /// The StatusKind of the case&apos;s newest RECORDED execution — case_status.kind, not the project&apos;s own name for it, because the name is renameable and the kind is the fixed aggregation class the contract declares. NULL exactly when the case has never been executed, which is the same fact never_executed asserts: both are derived from one row by one statement so they cannot disagree.
    /// </summary>
    public string? LastStatusKind { get; private set; }

    /// <summary>
    /// When that execution was recorded. Recorded means status_id IS NOT NULL — creating a run writes one empty execution per case in scope (§42), so a case in a freshly planned run has an execution row and has never been executed. This is the same fact long_unexecuted is derived from, one cutoff later.
    /// </summary>
    public DateTime? LastExecutedAt { get; private set; }

    /// <summary>
    /// The release that execution belonged to, copied off test_execution.release_version rather than joined back through test_run (V1: that join is the one in every slow-query report). NULL for a run outside a release, which is a real state and the only member of the contract&apos;s lastResult object that may be null while the object is present.
    /// </summary>
    public string? LastReleaseVersion { get; private set; }

    /// <summary>
    /// The name of the configuration the case&apos;s newest RECORDED execution ran under — joined off test_run through the execution&apos;s run by the same statement that writes last_status_kind, so the four columns of a last result cannot disagree (V45). The NAME and not the id, because the contract declares a string and a configuration is unique by name within a project; a rename leaves this stale until the next recompute, which is the ordinary property of a read model. NULL on a case that has never been executed, and on a row written before V72 until the next recompute reaches it.
    /// </summary>
    public string? LastConfigurationName { get; private set; }
}
