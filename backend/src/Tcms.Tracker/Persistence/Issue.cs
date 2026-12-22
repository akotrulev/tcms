using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Issue.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// ONE table for all three levels, with a self-referencing parent_id and an issue_type FK (scope §4). DELIBERATELY NOT JIRA&apos;S SHAPE: there a Sub-task is a second-class citizen that cannot be estimated or moved independently. Here a Task is a first-class issue that happens to have a parent — which is what lets a dev and a QA each hold a Task under one Story.
/// </summary>
public sealed partial class Issue : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Issue()
    {
    }
#pragma warning restore CS8618

    /// <summary>
    /// Carried from the retired work-item row for a migrated issue, so derived_item_annotation&apos;s (source_type, source_id) still resolves. That table survives M1 (D11) and its rows are somebody&apos;s private notes — a fresh id here would have orphaned every one of them silently. The source table was dropped in V4, one task after the copy; carrying the id is why that drop cost nothing.
    /// </summary>
    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// The number behind the key, from project_key_sequence via project.ProjectKeys. THE ONLY COLUMN THAT MAY ORDER ISSUE KEYS — sorting on issue_key puts ACME-100 before ACME-2, which is the defect this column exists to make unavailable rather than merely discouraged.
    /// </summary>
    public long KeySeq { get; private set; }

    /// <summary>
    /// ACME-124. STORED rather than composed on read from project.key || key_seq, and the reason is the same one doc_link.external_host records: what is rendered and what is typed into a commit message must not be derived from something that can move underneath it. settings-general.html promises &quot;existing links keep working if it changes&quot; — a composed key would silently rewrite every historical reference the moment a project was rekeyed.
    /// </summary>
    public string IssueKey { get; private set; }

    public Guid TypeId { get; private set; }

    public Guid StatusId { get; private set; }

    /// <summary>
    /// ON DELETE RESTRICT, not CASCADE. Deleting an epic that holds seventeen stories is either a cascade nobody asked for or seventeen orphans; the endpoint answers 409 and names the count. The depth rule this column carries is enforced in the service against issue_type.level, not by a constraint — a CHECK cannot reach through two rows to compare levels.
    /// </summary>
    public Guid? ParentId { get; private set; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    /// <summary>
    /// An ordered array of {id, text, done}. JSONB rather than a table because nothing joins to a criterion, nothing reports on one, and the whole list is written by one form in one request — a table would buy referential integrity for an edge that has no other end.
    /// </summary>
    public string AcceptanceCriteria { get; private set; }

    public string Priority { get; private set; }

    /// <summary>
    /// HOURS, NOT STORY POINTS (D8, decided 2026-08-30). Hours are directly comparable to the actuals M6 records, so estimate-vs-actual and budget burn work with no conversion — which is what matters on contracted client work, where the estimate and the invoice have to be the same unit. THE KNOWN COST, recorded rather than discovered later: hours read as commitments and get quoted back at you, and D6 removed sprints, so there is NO VELOCITY to recalibrate them against. The mitigation is that every page naming a percentage also names its basis.
    /// </summary>
    public decimal? EstimateHours { get; private set; }

    /// <summary>
    /// Epics only — a body of work has a span; a story has a due date. Null on every other level, and the service refuses to set it there rather than the column allowing a value nothing renders.
    /// </summary>
    public DateOnly? StartDate { get; private set; }

    public DateOnly? TargetDate { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public Guid? AssigneeId { get; private set; }

    public Guid? ReporterId { get; private set; }

    /// <summary>
    /// When this issue entered its CURRENT status. Cycle time is unanswerable from a row that holds only the current status and when it was created (009 review R12), and this is the cheap half of the answer — the full history is audit_event, and issue_fact carries this forward for M9.
    /// </summary>
    public DateTime StatusEnteredAt { get; private set; }

    /// <summary>
    /// When it FIRST reached a DONE-kind status, and never cleared by a reopen. A reopened issue has been done once, and a lead time computed from a cleared column would silently lengthen every time somebody reopened something.
    /// </summary>
    public DateTime? DoneAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    /// <summary>
    /// Soft delete, inherited from the retired work-item table and REQUIRED rather than stylistic. Scope §3: a downstream time entry or invoice line will hold an id into this table WITH NO FOREIGN KEY, because the module rule forbids one — and those tables arrive with M6 and M8, which is why neither is named here as an identifier. A hard delete orphans them silently; this is the mitigation the module rule is paid for with.
    /// </summary>
    public DateTime? DeletedAt { get; private set; }

    public long LockVersion { get; private set; }

    public string? CreatedIdempotencyKey { get; private set; }

    /// <summary>
    /// The backlog position, as arbitrary-precision NUMERIC and deliberately WITHOUT a precision: a midpoint between two neighbours always exists, so placing one issue never rewrites another. A fixed scale runs out of midpoints after about a dozen inserts between one pair and then returns a value equal to a neighbour&apos;s, silently. Growth is bounded by RankService, which respaces the project when a midpoint would need more than twelve fractional digits. Project-wide and not per board, so two boards over one project cannot disagree about what is next. Not unique: concurrent inserts into one project may tie, and created_at breaks it.
    /// </summary>
    public decimal Rank { get; private set; }

    /// <summary>
    /// The target release, or NULL. Nullable on purpose: not all work belongs to a version, and requiring one would force a junk release per stray bug — the same argument scope §4 makes for an optional epic. There is no join table (D6): an issue has at most one target release, and a version shipped from two projects is two releases (D13), so a many-to-many would model a relationship this product has decided does not exist.
    /// </summary>
    public Guid? ReleaseId { get; private set; }

    /// <summary>
    /// D30 — a hint that this issue is a good candidate for an LLM, and the default filter of the assistant&apos;s queue. A boolean and a filter, NOT an assignment target (D26): assignment stays person to person.
    /// </summary>
    public bool AgentEligible { get; private set; }

    /// <summary>
    /// The pull request an assistant (or a person) opened, reported back through PATCH. This product opens no PR — the local agent does, with the developer&apos;s own git (D25). The change is recorded on the issue&apos;s history, shown as &quot;attached PR&quot;.
    /// </summary>
    public string? PrUrl { get; private set; }

    /// <summary>
    /// The stack this issue is worked in, or NULL. Epics carry none (they span stacks). RESTRICT on delete: once an issue, deleted or not, has carried a stack, the stack cannot be deleted.
    /// </summary>
    public Guid? StackId { get; private set; }

    /// <summary>
    /// NULL with a release_id means the issue TARGETS that release; set means its work is IN the release. Readiness and burn-up count both as scope and only the second as done.
    /// </summary>
    public DateTime? ReleaseIncludedAt { get; private set; }

    /// <summary>
    /// When the issue was marked Blocked; NULL = not blocked. Set exactly when blocked_reason is.
    /// </summary>
    public DateTime? BlockedAt { get; private set; }

    /// <summary>
    /// Why the issue is blocked, 1 to 500 characters; NULL = not blocked.
    /// </summary>
    public string? BlockedReason { get; private set; }

    /// <summary>
    /// Who marked it blocked; NULL when not blocked.
    /// </summary>
    public Guid? BlockedBy { get; private set; }

    /// <summary>
    /// Set when a merged pull request could not complete the issue; cleared on entering any DONE-kind status, on include, and when a delivering pull request opens.
    /// </summary>
    public string? MergeWaiting { get; private set; }

    public Guid? AreaId { get; private set; }

    public Guid? AudienceId { get; private set; }

    /// <summary>
    /// One plain line saying what changes, written by sorting or by hand (plan 040).
    /// </summary>
    public string? Summary { get; private set; }

    /// <summary>
    /// A name sorting offers that is not yet in the Area list. Not an entity: a Manager accepts or dismisses the name.
    /// </summary>
    public string? ProposedArea { get; private set; }

    /// <summary>
    /// A signed-in person set or confirmed the value, an empty one included; sorting never changes it then. The same holds for audience_confirmed, stack_confirmed and summary_confirmed.
    /// </summary>
    public bool AreaConfirmed { get; private set; }

    public bool AudienceConfirmed { get; private set; }

    public bool StackConfirmed { get; private set; }

    public bool SummaryConfirmed { get; private set; }

    /// <summary>
    /// Set while the issue waits to be sorted; also the revision an apply echoes.
    /// </summary>
    public DateTime? SortRequestedAt { get; private set; }

    /// <summary>
    /// Runs that took the issue without answering; reset by a new request.
    /// </summary>
    public short SortAttempts { get; private set; }

    /// <summary>
    /// The part of its area the cut, or a person, gave the issue; NULL until one did.
    /// </summary>
    public short? ReleasePart { get; private set; }

    /// <summary>
    /// The area the issue had when release_part was written. No foreign key: it is compared with issue.area_id and never joined, so that a part given under another area is ignored.
    /// </summary>
    public Guid? ReleasePartAreaId { get; private set; }

    /// <summary>
    /// The release the issue is in cannot close until it has passed.
    /// </summary>
    public bool MustTest { get; private set; }
}
