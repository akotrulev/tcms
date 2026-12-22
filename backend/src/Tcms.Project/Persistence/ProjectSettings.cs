using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ProjectSettings.Behaviour.cs.
namespace Tcms.Project.Persistence;

/// <summary>
/// Per-project policy, one row per project (V23). Created with the project and backfilled here for existing ones; a missing row is nonetheless read as the defaults, never as an error.
/// </summary>
public sealed partial class ProjectSettings : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ProjectSettings()
    {
    }
#pragma warning restore CS8618

    public Guid ProjectId { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// Plan §6g: review is opt-in PER PROJECT AND PER ARTIFACT TYPE, off by default. When false the reviewer apparatus does not exist for this artifact type — no review row is opened, no peer verdict can be recorded, and the client renders no panel. The STATUS LADDER is unaffected: turning review off must not retire the four statuses a project has been using since M1.
    /// </summary>
    public bool ReviewEnabledCase { get; private set; }

    public bool ReviewEnabledSuite { get; private set; }

    public bool ReviewEnabledPlan { get; private set; }

    /// <summary>
    /// Plan §6g&apos;s &quot;configurable minimum peer reviews before approval is offered (default 0)&quot;. COPIED ONTO EACH REVIEW at submission (review.required_peer_reviews) and read from there, so raising the bar does not move the goalposts under a review already in flight.
    /// </summary>
    public int RequiredPeerReviews { get; private set; }

    /// <summary>
    /// FALSE means §6g&apos;s author-cannot-approve-own-work rule is ON — the default, and the setting §6g calls the single most valuable one here. Stored in the positive so no consumer has to read a double negative. &quot;Author&quot; is who SUBMITTED the review, not who created the artifact: the submitter is the person putting it forward for sign-off.
    /// </summary>
    public bool AuthorMayApproveOwnWork { get; private set; }

    /// <summary>
    /// Plan §6g: what an edit to an APPROVED artifact does. RETAIN (default) leaves the approval in place and marks it stale — ReviewPanel already renders that. RE_REVIEW returns the artifact to DRAFT so approval must be re-earned. The demotion is NOT gated on *:approve: it is a consequence the project configured, not an act the editor requested — see LifecycleLadder.
    /// </summary>
    public string EditAfterApproval { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// Plan §6g&apos;s gating rule for cases, opt-in and OFF by default. When true, creating a run whose resolved case set contains any case that is not lifecycle_status = &apos;APPROVED&apos; is refused with 409 naming the offending keys — whether the set came from an explicit caseIds list or from the expansion of a plan&apos;s scope, because otherwise the plan is the bypass. Deliberately INDEPENDENT of review_enabled_case: §6g&apos;s opt-in suppresses the reviewer apparatus, not the status ladder, and a project can want approved-only runs without peer review. Overridable per request by a holder of case:approve, who could reach the same state by approving first.
    /// </summary>
    public bool RequireApprovedCaseForRun { get; private set; }

    /// <summary>
    /// The §6g opt-in for documentation pages (V71, plan 005 S9b). Off by default; when true a DOC review can be opened and doc:review verdicts recorded. Turning it off does not close open DOC reviews — the same rule as the other three.
    /// </summary>
    public bool ReviewEnabledDoc { get; private set; }

    /// <summary>
    /// D33 — &quot;Require review to close issues&quot;. OFF BY DEFAULT. When true and author_may_approve_own_work is false, an issue&apos;s assignee may not move it into a DONE-kind status; a second person must. Off by default because the opposite would dead-end a one-person company the moment its own assistant worked a task (A6).
    /// </summary>
    public bool ReviewEnabledIssue { get; private set; }

    /// <summary>
    /// 016 D-g — &quot;Track time on this project&quot; (settings-general.html). ON by default. Off hides the surfaces; it never deletes an entry, because hours somebody worked are not a display setting.
    /// </summary>
    public bool TrackTime { get; private set; }

    /// <summary>
    /// The most issues one part of an area holds when a release is cut; NULL means an area is never split. A project with no settings row reads as 9.
    /// </summary>
    public short? ReleaseAreaLimit { get; private set; }
}
