using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueFact.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// Event-fed read projection of issue state, for reporting, time and billing to join WITHOUT importing tracker. Deliberately duplicates dimensions to avoid joins, exactly as execution_fact does. ONE WRITER — tracker.IssueFactProjection. A downstream module writing here is the failure scope §3 names by name.
/// </summary>
public sealed partial class IssueFact : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IssueFact()
    {
    }
#pragma warning restore CS8618

    public Guid IssueId { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string IssueKey { get; private set; }

    public string Title { get; private set; }

    public string TypeName { get; private set; }

    public string TypeLevel { get; private set; }

    public bool CountsTowardCompletion { get; private set; }

    public string StatusName { get; private set; }

    public string StatusKind { get; private set; }

    public Guid? EpicId { get; private set; }

    public Guid? ParentId { get; private set; }

    public Guid? AssigneeId { get; private set; }

    public decimal? EstimateHours { get; private set; }

    /// <summary>
    /// NULL until M3, which is when a release exists to point at. The column is here rather than in V5 because release_assigned_at beside it is the &quot;scope added after the release was created&quot; measure, and a timestamp cannot be backfilled for assignments that already happened.
    /// </summary>
    public Guid? ReleaseId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime StatusEnteredAt { get; private set; }

    public DateTime? DoneAt { get; private set; }

    /// <summary>
    /// When this issue was FIRST pointed at its current release. The burn-up&apos;s scope line is the difference between this and release.created_at (M9), and it is the one number in that chart that cannot be reconstructed after the fact.
    /// </summary>
    public DateTime? ReleaseAssignedAt { get; private set; }

    /// <summary>
    /// Mirrors issue.deleted_at rather than the row being removed, because reporting over a closed period must not change when somebody tidies the backlog afterwards.
    /// </summary>
    public DateTime? DeletedAt { get; private set; }

    /// <summary>
    /// issue.stack_id, projected by IssueFactProjection, the one writer.
    /// </summary>
    public Guid? StackId { get; private set; }

    /// <summary>
    /// issue.release_included_at, projected by IssueFactProjection: the done half of the counted set.
    /// </summary>
    public DateTime? ReleaseIncludedAt { get; private set; }
}
