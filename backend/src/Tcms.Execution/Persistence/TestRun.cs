using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TestRun.Behaviour.cs.
namespace Tcms.Execution.Persistence;

public sealed partial class TestRun : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TestRun()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid? PlanId { get; private set; }

    public Guid ConfigurationId { get; private set; }

    /// <summary>
    /// TR-1 — sequential per COMPANY, immutable (§6t).
    /// </summary>
    public string Key { get; private set; }

    public long KeySeq { get; private set; }

    public string Name { get; private set; }

    public string Status { get; private set; }

    public string? ReleaseVersion { get; private set; }

    /// <summary>
    /// Computed on write from release_version — semver parsed to %05d.%05d.%05d, then a PRECEDENCE FLAG (0 pre-release, 1 release), then any suffix verbatim: 4.3.0-rc.1 is &quot;00004.00003.00000.0-rc.1&quot; and 4.3.0 is &quot;00004.00003.00000.1&quot;. Non-parsing values fall back to raw collation. Two silent wrong answers, not one: without the padding &quot;1.10&quot; sorts before &quot;1.9&quot;, and without the flag a release key is a PREFIX of its own release candidate&apos;s and the candidate reads as newer (V44, §6q).   THE FLAG IS A DIGIT AND NOT A &apos;~&apos; SENTINEL because this column is ordered by Postgres under a libc collation that weights punctuation below letters, where the sentinel is a no-op — it works under C and ICU and fails under the collation in use. See V44 §1 and ReleaseSortKey.   Precedence AMONG pre-releases is still text order, so -rc.10 sorts before -rc.9: a known limit pinned by ReleaseSortKeyTest, not an oversight.
    /// </summary>
    public string? ReleaseSortKey { get; private set; }

    /// <summary>
    /// Distinct from release_version. Conflating them costs the ability to ask whether 4.3.0 improved between build 4470 and 4471 — the question during a release stabilization.
    /// </summary>
    public string? BuildNumber { get; private set; }

    public string? CommitSha { get; private set; }

    public string? Branch { get; private set; }

    /// <summary>
    /// The DOOR the request came through, never the caller&apos;s role — MANUAL (a person, including an Automation Service token through the public endpoint), INGESTED (a posted report), SCHEDULED (a run_schedule fired, V68). A SCHEDULED run has a null created_by and a null actor on its audit row.
    /// </summary>
    public string Source { get; private set; }

    public DateTime? StartedAt { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// As test_plan.created_idempotency_key. It matters more here: a replayed run create would materialise a SECOND set of executions, splitting one tester&apos;s results across two runs that each report a pass rate over a denominator nobody intended.
    /// </summary>
    public string? CreatedIdempotencyKey { get; private set; }

    /// <summary>
    /// What this run was ASKED for — {planId, caseIds, suiteIds, tags}, normalised, as sent. Provenance only: the run&apos;s contents are its test_execution rows and nothing re-resolves them. NULL for every run created before V61 and for every run opened by ingestion, where there was no request. A reader must show NULL as &quot;not recorded&quot;, never as &quot;no scope&quot;.
    /// </summary>
    public string? ScopeRequest { get; private set; }

    /// <summary>
    /// Resolved from release_version by tcms_test_run_release_link() on insert, and NULL when no release row of that version existed at the time — which, given D14&apos;s no-backfill, is every run in every existing instance. THAT IS WHY READINESS DOES NOT READ THIS COLUMN: it matches execution_fact.release_version as text, so a version with three hundred executions against it is never reported as untested (plan 013 D-b). This column is here for M9&apos;s burn-up and M4&apos;s importer, and because adding a foreign key to this table later is a lock on the busiest table in the product. It is deliberately NOT mapped on the TestRun entity: a mapped column needs a reader and a writer or an entry in one of ArchitectureRulesTest&apos;s two by-decision lists, and §38&apos;s rule stands — mapping a column nothing here maintains is how it comes to disagree with the field it derives from.
    /// </summary>
    public Guid? ReleaseId { get; private set; }

    /// <summary>
    /// The stack name CI posted with release_version, kept as text like release_version: CI passes a string. NULL when CI named only a version, which matches a release when exactly one stack has it.
    /// </summary>
    public string? ReleaseStack { get; private set; }
}
