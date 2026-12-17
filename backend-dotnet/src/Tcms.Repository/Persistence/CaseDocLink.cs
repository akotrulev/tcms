using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CaseDocLink.Behaviour.cs.
namespace Tcms.Repository.Persistence;

/// <summary>
/// A read model in `repository`, mirroring doc_link from the case end — one row per link from a live case to a block of a live page. Written only by DocumentationFacts, replaced whole per company on every refresh. doc_link is the source of truth; this is what the case detail may read without naming another module&apos;s tables on a request path (§3 lesson 4).
/// </summary>
public sealed partial class CaseDocLink : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private CaseDocLink()
    {
    }
#pragma warning restore CS8618

    /// <summary>
    /// The doc_link row this mirrors, carried rather than minted: it is what the contract&apos;s DocLink.id means, and it makes the two tables joinable by hand.
    /// </summary>
    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid CaseId { get; private set; }

    /// <summary>
    /// DOC_BLOCK, EXTERNAL_GIT, EXTERNAL_URL or EXTERNAL_ISSUE. ~~Always DOC_BLOCK~~ — superseded by V47 (the two external kinds got their first writer) and extended by V75 (the issue kind). The value is copied from doc_link and interpreted by the case detail&apos;s Links panel, which is the only reader.
    /// </summary>
    public string TargetKind { get; private set; }

    public string Relationship { get; private set; }

    /// <summary>
    /// Null for an external target — see ck_case_doc_link_target. The four block coordinates were NOT NULL until V47, when the mirror stopped being a mirror of one kind.
    /// </summary>
    public Guid? PageId { get; private set; }

    /// <summary>
    /// DOC-1. Copied from doc_page along with the title and the block excerpt, because the request path may not read doc_page. Stale between refreshes by construction; the refresh runs on the documentation.links_changed event and hourly.
    /// </summary>
    public string? PageKey { get; private set; }

    public string? PageTitle { get; private set; }

    public Guid? BlockId { get; private set; }

    /// <summary>
    /// The first 200 characters of the block&apos;s text, with a trailing ellipsis when it was cut — a quotation trimmed without a mark is a claim about where the spec ends. NULL when the block has no text, so an absent excerpt has one spelling.
    /// </summary>
    public string? BlockExcerpt { get; private set; }

    /// <summary>
    /// The linked page&apos;s content changed after this case&apos;s content last changed — newest doc_page_version against newest test_case_version, never updated_at on either side (see V46&apos;s header, and ApprovalFacts for the same refusal). PAGE granularity, not block: doc_block carries no timestamp, so an edit elsewhere on the page raises it too. ALWAYS FALSE FOR AN EXTERNAL TARGET — and the reason DIFFERS BY KIND, which is why this sentence is two and not one. For EXTERNAL_GIT (V47 §3) the sha PINS the lines, so what could go out of date is the pin, and that is a different question this column must not be read as answering. For EXTERNAL_ISSUE (V75, 004 D13) there is no pin at all: the row carries NO derived meaning, so there is nothing for a freshness marker to be about. One sentence covering both would be wrong about one of them.
    /// </summary>
    public bool Stale { get; private set; }

    public string? ExternalRepo { get; private set; }

    public string? ExternalPath { get; private set; }

    public int? ExternalLineStart { get; private set; }

    public int? ExternalLineEnd { get; private set; }

    /// <summary>
    /// Mandatory for EXTERNAL_GIT and the reason the kind is worth having: an unpinned line range silently points at different code after the next commit, which is a link that lies rather than a link that breaks (open question #26, plan §6m).
    /// </summary>
    public string? ExternalCommitSha { get; private set; }

    public string? ExternalUrl { get; private set; }

    public string? ExternalProvider { get; private set; }

    /// <summary>
    /// Copied from doc_link.external_issue_id — the tracker&apos;s stable id, which is the ONLY thing this row can render for a viewer who cannot preview the issue. The chip says &quot;&lt;Provider&gt; issue &lt;id&gt;&quot; and never a key parsed from external_url (004 D17).
    /// </summary>
    public string? ExternalIssueId { get; private set; }

    /// <summary>
    /// Copied from doc_link.external_host. What the Links panel matches against the project&apos;s bindings to decide whether a preview is even possible — there is no binding id on either side (D18), so a deleted binding degrades the chip and cascades nothing.
    /// </summary>
    public string? ExternalHost { get; private set; }
}
