using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueDocLink.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// A read model in `tracker`, mirroring doc_link from the issue end — case_doc_link field for field, INCLUDING stale. Written only by DocLinkProjection, replaced whole per company on every refresh. doc_link is the source of truth; this is what the epic screen may read without naming another module&apos;s tables on a request path (§3 lesson 4). THE WRITE LIVES IN documentation — POST …/blocks/{blockId}/links with sourceType ISSUE — because that module owns doc_link and tracker may not import it.
/// </summary>
public sealed partial class IssueDocLink : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IssueDocLink()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid IssueId { get; private set; }

    public string TargetKind { get; private set; }

    public string Relationship { get; private set; }

    public Guid? PageId { get; private set; }

    public string? PageKey { get; private set; }

    public string? PageTitle { get; private set; }

    public Guid? BlockId { get; private set; }

    /// <summary>
    /// The first 200 characters of the block&apos;s text WHEN IT WAS LINKED, with a trailing ellipsis when it was cut. Not the current text — that is the entire point of `stale`: story H1 says an epic linked to a spec block should say so when the spec moves underneath it, and re-confirming replaces this with the current text and clears the flag.
    /// </summary>
    public string? BlockExcerpt { get; private set; }

    /// <summary>
    /// The linked page changed after this issue last did — newest doc_page_version against issue.updated_at. PAGE granularity, not block: doc_block carries no timestamp, so an edit elsewhere on the page raises it too. ALWAYS FALSE FOR AN EXTERNAL TARGET, for case_doc_link.stale&apos;s two reasons — a git range is PINNED by its sha, and an external issue carries no derived meaning for a freshness marker to be about.
    /// </summary>
    public bool Stale { get; private set; }

    public string? ExternalRepo { get; private set; }

    public string? ExternalPath { get; private set; }

    public int? ExternalLineStart { get; private set; }

    public int? ExternalLineEnd { get; private set; }

    public string? ExternalCommitSha { get; private set; }

    public string? ExternalUrl { get; private set; }

    public string? ExternalProvider { get; private set; }

    public string? ExternalIssueId { get; private set; }

    public string? ExternalHost { get; private set; }
}
