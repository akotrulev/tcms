using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Release.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// The only planning cadence in this product (scope D6). There are no sprints, no velocity and no burndown, and a release is not a container: an issue points AT one through a nullable FK, with no join table. It is the one object both halves of this product care about — delivery asks whether the stories for 2.4 are done, QA already asks whether the runs for 2.4 passed, and release readiness is those two joined, which is the question neither a tracker nor a test tool answers alone. Project-scoped per D13.
/// </summary>
public sealed partial class Release : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Release()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Version { get; private set; }

    /// <summary>
    /// Computed on write from version by com.tcms.api.ReleaseSortKey — %05d.%05d.%05d.&lt;precedence&gt;, so 1.10 sorts after 1.9 AND 4.3.0-rc.1 before 4.3.0. Getting this wrong is silent: text collation answers about a release from three months ago with a number that looks exactly right. Never accepted from a caller; Release.rename is the one place it and `version` change.
    /// </summary>
    public string SortKey { get; private set; }

    public string? Description { get; private set; }

    public DateOnly? TargetDate { get; private set; }

    /// <summary>
    /// OPEN, CUT or CLOSED, one way. A stack has at most one OPEN release: it takes edits and issues being targeted or moved in. CUT freezes the release and awaits its tests; CLOSED is shipped. Replaces PLANNED and RELEASED (plan 036).
    /// </summary>
    public string Status { get; private set; }

    /// <summary>
    /// M9&apos;s burn-up baseline (009 review R12), not audit furniture. &quot;Scope added after the release was created&quot; is the count of issues whose issue_fact.release_assigned_at is later than this, and that comparison is the one line of the burn-up chart that cannot be reconstructed after the fact. Never edited.
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// The stack this release belongs to. Nullable only between V19 and V20; V20 makes it NOT NULL once every old release is deleted (system plan 024 D5). Version uniqueness and the one-open-release rule are both per stack.
    /// </summary>
    public Guid StackId { get; private set; }

    /// <summary>
    /// When the release left OPEN. Set exactly when status is not OPEN, so a CUT or CLOSED row always says when it was frozen.
    /// </summary>
    public DateTime? CutAt { get; private set; }

    /// <summary>
    /// When the release was closed. Set exactly when status is CLOSED. Replaces the old released column, which was the same moment under a name that said nothing about the cut.
    /// </summary>
    public DateTime? ClosedAt { get; private set; }

    /// <summary>
    /// Who cut the release. NULL while it is OPEN, and on a release no person cut, such as an imported one.
    /// </summary>
    public Guid? CutBy { get; private set; }

    /// <summary>
    /// When a person marked the cut release as in production, or NULL. A release closed by import has none.
    /// </summary>
    public DateTime? ProductionAt { get; private set; }

    /// <summary>
    /// Who marked it in production; NULL with release.production_at.
    /// </summary>
    public Guid? ProductionBy { get; private set; }

    /// <summary>
    /// Who closed the release. NULL until then, and on a release no person closed, such as an imported one.
    /// </summary>
    public Guid? ClosedBy { get; private set; }
}
