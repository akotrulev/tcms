using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in DocLink.Behaviour.cs.
namespace Tcms.Documentation.Persistence;

/// <summary>
/// Requirements ARE doc blocks — there is no requirement table. The coverage matrix is a query over this edge where source_type = TEST_CASE, joined to latest results (ERD resolved #18).
/// </summary>
public sealed partial class DocLink : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private DocLink()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string SourceType { get; private set; }

    public Guid SourceId { get; private set; }

    /// <summary>
    /// DOC_BLOCK, EXTERNAL_GIT, EXTERNAL_URL or EXTERNAL_ISSUE (V75). NO TITLE COLUMN AND NO STATUS COLUMN accompanies the issue kind, and the absence is different in kind from the missing key: the key is absent because it MOVES, the title and status because they were FETCHED WITH ONE PERSON&apos;S CREDENTIAL (004 D5/D15) and a shared row would serve them to somebody who cannot see the issue. Both are fetched live, per viewer, and never stored.
    /// </summary>
    public string TargetKind { get; private set; }

    public Guid? TargetBlockId { get; private set; }

    public string? ExternalRepo { get; private set; }

    public string? ExternalPath { get; private set; }

    public int? ExternalLineStart { get; private set; }

    public int? ExternalLineEnd { get; private set; }

    public string? ExternalCommitSha { get; private set; }

    public string? ExternalUrl { get; private set; }

    /// <summary>
    /// What the source claims about the target: VERIFIES is counted as coverage, DERIVED_FROM and REFERENCES are not. The ONLY field on this row that may be updated after creation (V48) — the target coordinates may not, because a link that silently changes what it points at is worse than one that is withdrawn and remade.
    /// </summary>
    public string Relationship { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    /// <summary>
    /// When the relationship was last corrected. NULL means never — the row still says what it said when it was created, which is a different fact from &quot;corrected at creation time&quot; and is why this is not defaulted to created_at (V48).
    /// </summary>
    public DateTime? UpdatedAt { get; private set; }

    /// <summary>
    /// Who last corrected the relationship. Nullable for created_by&apos;s reason: an actor may be a token or a job, and no FK to app_user, so removing a user does not remove the trace (V48).
    /// </summary>
    public Guid? UpdatedBy { get; private set; }

    /// <summary>
    /// Which adapter reads this row. Free text with no CHECK, matching defect_link.provider (D9/D20): a fourth tracker is an adapter and not a migration. Compare tracker_binding.provider, which IS checked because it SELECTS an adapter that must exist.
    /// </summary>
    public string? ExternalProvider { get; private set; }

    /// <summary>
    /// The tracker&apos;s OWN STABLE ID — Jira&apos;s numeric issue id, ADO&apos;s work-item id (004 D17). Immutable across a project move on both providers, which is the whole reason it and not the key is what is stored. THERE IS NO external_issue_key COLUMN and there must not be: a key moves. The consequence is a rule — NO DISPLAY LABEL IS EVER DERIVED FROM external_url. Parsing PAY-991 out of a stored URL gives a string that looks current, cannot be known to be stale, and lies after exactly the event id-only was chosen to survive.
    /// </summary>
    public string? ExternalIssueId { get; private set; }

    /// <summary>
    /// The tracker site this id belongs to. STORED, NEVER PARSED OUT OF external_url — the same rule as the label. An id is only unique within a host, so identity is (provider, host, id): two bindings to different sites holding the same numeric id are two different issues. This column is also what replaces a binding_id (D18): a foreign key from this table into `integration`&apos;s would be a forbidden cross-module edge AND would cascade a binding&apos;s deletion into somebody&apos;s traceability record. The reader matches (provider, host) against the project&apos;s current bindings, finds none after a deletion, and renders a degraded chip.
    /// </summary>
    public string? ExternalHost { get; private set; }
}
