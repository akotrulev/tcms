using NpgsqlTypes;
using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TestCase.Behaviour.cs.
namespace Tcms.Repository.Persistence;

public sealed partial class TestCase : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TestCase()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// The folder this case is FILED in, or NULL for an unfiled case (V31). One of the three arms of suite membership — the other two are suite_case (added individually) and suite_tag_rule (matched by tag), and a case reachable from three suites carries no row here it did not already have. Nullable since V31: a case may be created before anybody has decided where it lives. Readers that group by it must render an explicit &quot;not filed&quot; bucket rather than dropping the row.
    /// </summary>
    public Guid? SuiteId { get; private set; }

    /// <summary>
    /// TC-1 — sequential per COMPANY (unique across all its projects), immutable, never reused, never renumbered, and immutable across a project move too (a collision is impossible since the namespace is the company). It ends up in commit messages and Jira tickets, so it must outlive everything (plan §6m, §6t). Display only: never an API path identifier.
    /// </summary>
    public string Key { get; private set; }

    /// <summary>
    /// The numeric part, stored separately BECAUSE KEYS DO NOT SORT LEXICOGRAPHICALLY: &quot;TC-10000&quot; sorts before &quot;TC-9999&quot; as text. Order by key_seq, display key. Same class of bug as test_run.release_sort_key.
    /// </summary>
    public long KeySeq { get; private set; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    public string? Objective { get; private set; }

    public string StepFormat { get; private set; }

    public string? GherkinSource { get; private set; }

    public string? ExpectedOutcome { get; private set; }

    public string Priority { get; private set; }

    public string? Severity { get; private set; }

    public int? EstimatedDurationSec { get; private set; }

    public Guid? OwnerId { get; private set; }

    public string LifecycleStatus { get; private set; }

    public string AutomationStatus { get; private set; }

    /// <summary>
    /// Single-valued match target for CI ingestion, unique per COMPANY (plan §6c) — so a CI job posts results without knowing which project owns the case, and a case moved between projects does not change where its key resolves. Selection tags live in case_automation_tag.
    /// </summary>
    public string? AutomationKey { get; private set; }

    public string? NotAutomatableReason { get; private set; }

    public int CurrentVersionNo { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// Generated, not trigger-maintained: every searchable field is same-row, so there is no INSERT path that can skip it. title weighted A, description/objective/expected outcome/Gherkin B (plan §6q). Never compute to_tsvector() at query time — that defeats the GIN index entirely.
    /// </summary>
    public NpgsqlTsVector? SearchVector { get; private set; }

    /// <summary>
    /// The Idempotency-Key the create request carried, so a retry returns THIS case instead of creating a second one. Opaque, client-supplied, write-once, and never read as data. NULL for every case created before V11 and for any caller that sends no key.
    /// </summary>
    public string? CreatedIdempotencyKey { get; private set; }

    /// <summary>
    /// The scenario&apos;s text at last import, verbatim from its Scenario: line to its last step. NOT provenance decoration — it is READ: a re-import compares the file&apos;s scenario against it and answers SKIP &quot;unchanged since import&quot;, so an unchanged folder re-imported mints no version and writes nothing. Without it every re-import rewrites every case and the version history fills with entries whose diff is empty.
    /// </summary>
    public string? ImportedSource { get; private set; }

    /// <summary>
    /// The path the caller supplied for the file this case came from. PROVENANCE, NOT A LOCATOR: the file lives in somebody&apos;s automation repository and this instance never held it, so nothing resolves this to content. Bounded at 1024 chars in Java rather than here — a longer path is a caller mistake worth a field error, not a truncation nobody sees.
    /// </summary>
    public string? ImportedPath { get; private set; }

    /// <summary>
    /// 1-based line of the Scenario: keyword in imported_path, so a reader can answer &quot;why does this case say that&quot; by opening the file at the right place. Stale the moment the file is edited, which is why it is recorded beside imported_source rather than trusted on its own.
    /// </summary>
    public int? ImportedLine { get; private set; }
}
