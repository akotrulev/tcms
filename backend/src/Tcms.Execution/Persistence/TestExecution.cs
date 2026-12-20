using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TestExecution.Behaviour.cs.
namespace Tcms.Execution.Persistence;

/// <summary>
/// The case x run instance. Deliberately has NO display key (plan §6t): an execution is always reached through its run or its case, nobody says &quot;TE-4038&quot; out loud, and a per-execution counter would be the highest-volume contention point in the schema for no benefit. It is identified by (run_id, case_id) and by its UUID.
/// </summary>
public sealed partial class TestExecution : ICompanyOwned
{
    private TestExecution()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// Denormalized from run -&gt; plan as a permission-scoping shortcut, avoiding a two-hop join on every access check.
    /// </summary>
    public Guid ProjectId { get; private set; }

    public Guid RunId { get; private set; }

    public Guid CaseId { get; private set; }

    /// <summary>
    /// THE PIN. Every result knows exactly which version of the case it executed — without this, editing a case silently rewrites history in every past run report (plan §2/§6j).
    /// </summary>
    public Guid CaseVersionId { get; private set; }

    public Guid? StatusId { get; private set; }

    /// <summary>
    /// Denormalized from test_run. Nearly every interesting query filters executions by release; joining back to the run on each would be the join in every slow-query report (plan §6q).
    /// </summary>
    public string? ReleaseVersion { get; private set; }

    public string? ReleaseSortKey { get; private set; }

    public Guid? AssigneeId { get; private set; }

    public Guid? ExecutedBy { get; private set; }

    public Guid? ExecutedByToken { get; private set; }

    public DateTime? ExecutedAt { get; private set; }

    public long? DurationMs { get; private set; }

    public string? Comment { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    /// <summary>
    /// Optimistic locking — multiple testers may work the same run concurrently.
    /// </summary>
    public long LockVersion { get; private set; }
}
