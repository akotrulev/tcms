using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TestPlan.Behaviour.cs.
namespace Tcms.Execution.Persistence;

public sealed partial class TestPlan : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TestPlan()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// TP-1 — sequential per COMPANY, immutable (§6t).
    /// </summary>
    public string Key { get; private set; }

    public long KeySeq { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    /// <summary>
    /// DRAFT → IN_REVIEW → APPROVED, and that is the whole ladder since V32 (M7). ACTIVE and CLOSED were removed because they described a plan being RUN, which is test_run&apos;s job — a plan is an outline of what must be tested, and whether it is under way is answered by its runs. Their history lives in audit_event&apos;s plan.started / plan.reopened / plan.closed rows.
    /// </summary>
    public string Status { get; private set; }

    public string? MilestoneName { get; private set; }

    public DateOnly? MilestoneDate { get; private set; }

    public string? EntryCriteria { get; private set; }

    /// <summary>
    /// Structured predicates, e.g. {&quot;metric&quot;:&quot;pass_rate&quot;,&quot;op&quot;:&quot;&gt;=&quot;,&quot;value&quot;:95}, so the plan page can evaluate them automatically rather than storing prose nobody can check (plan §6p).
    /// </summary>
    public string? ExitCriteria { get; private set; }

    public int CurrentVersionNo { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// The Idempotency-Key the create request carried, so a retry returns THIS plan instead of creating a second one. Opaque, client-supplied, write-once, never read as data. NULL for every plan created before V14 and for any caller that sends no key.
    /// </summary>
    public string? CreatedIdempotencyKey { get; private set; }

    /// <summary>
    /// Free prose: what this plan says will be tested. NOT the plan&apos;s scope ITEMS — plan_scope_item is which cases it covers, and the two meanings of &quot;scope&quot; live on one aggregate (§97 D6). Served as `scopeText`; NULL is &quot;nobody has written one&quot;, which is not the same as an empty string somebody cleared.
    /// </summary>
    public string? ScopeText { get; private set; }

    /// <summary>
    /// Free prose: what is deliberately not tested here. Its whole value is being explicit — an absent out-of-scope section reads as an oversight to the person signing the release off.
    /// </summary>
    public string? OutOfScopeText { get; private set; }

    /// <summary>
    /// When this plan was put away, or NULL while it is in the working list (V65, audit D2). A VISIBILITY fact and orthogonal to status: any of DRAFT/IN_REVIEW/APPROVED may be archived, archiving preserves the status, and an archived plan can still be read, edited, approved, run and deleted. It exists because V32 removed CLOSED — a plan that runs were executed against can never be deleted (PlanDeleteService 409s) and had no way at all to leave the list. WHO archived it lives in audit_event (plan.archived / plan.unarchived), exactly as the actor behind project.archived_at does — this table deliberately grows no actor column beside this one, because a column written on every archive and read by nothing is a finding.
    /// </summary>
    public DateTime? ArchivedAt { get; private set; }
}
