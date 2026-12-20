using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueStatus.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// The statuses ONE project uses, in order. D2: one canonical status per issue, and boards map statuses onto columns rather than owning them — which is what stops two boards over the same work from disagreeing about where a card is.
/// </summary>
public sealed partial class IssueStatus : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IssueStatus()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; }

    /// <summary>
    /// What the status MEANS, so every percentage in the product can be computed without knowing what this project called its columns. EVERY completion figure is DONE over the counted total; IN_PROGRESS IS NOT PARTIAL CREDIT (D8) — a number that moves before anything ships is the number people learn to distrust, and once distrusted it is decoration. The same column case_status.kind already is for executions, for the same reason.
    /// </summary>
    public string Kind { get; private set; }

    public int Position { get; private set; }

    /// <summary>
    /// At most one per project, which uq_issue_status_one_blocking enforces over the true rows only. Entering this status records issue.blocked_from_status_id and leaving it clears that; the remembered origin is a legal target without an issue_transition row, because listing ten reverse pairs would make &quot;back to where it was&quot; indistinguishable from &quot;to anywhere&quot; (021 D-b, D-c). NOT a fourth issue_status.kind: blocked work is in flight and not done, which is what IN_PROGRESS already means to every percentage in the product.
    /// </summary>
    public bool Blocking { get; private set; }

    /// <summary>
    /// What automation means by this status — TO_DO, WORKING, IN_REVIEW or DONE — whatever the project named it; NULL when it has none. At most one status per role per project (uq_issue_status_role). Read-only through the API, and a status with a role cannot be removed (plan 037 D13).
    /// </summary>
    public string? Role { get; private set; }
}
