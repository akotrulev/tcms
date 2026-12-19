using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in DocPage.Behaviour.cs.
namespace Tcms.Documentation.Persistence;

public sealed partial class DocPage : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private DocPage()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid SpaceId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid? ParentId { get; private set; }

    /// <summary>
    /// DOC-1 — sequential per COMPANY, immutable (§6t).
    /// </summary>
    public string Key { get; private set; }

    public long KeySeq { get; private set; }

    public LTree Path { get; private set; }

    public string Slug { get; private set; }

    public string Title { get; private set; }

    public string Status { get; private set; }

    public int CurrentVersionNo { get; private set; }

    /// <summary>
    /// Trigger-maintained, NOT generated, because the content lives in doc_block and a generation expression may only read its own row. Maintained from both sides: the page trigger on title change, the block trigger on any content change.
    /// </summary>
    public NpgsqlTsVector? SearchVector { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// The kind of artifact this page documents, or NULL for a free-standing page. Opaque: no FK, and nothing joins on it — see V29&apos;s header for why the reference cannot live on either side as a key.
    /// </summary>
    public string? SubjectType { get; private set; }

    /// <summary>
    /// The documented artifact&apos;s id. Paired with subject_type by ck_doc_page_subject_paired.
    /// </summary>
    public Guid? SubjectId { get; private set; }

    /// <summary>
    /// As suite.created_idempotency_key. It matters more here: a page is a link target, so two copies of one specification split traceability across two sets of block ids and deleting the loser destroys its links rather than merging them. NULL for every page created before V42, for any caller that sends no key, and for a page created on a plan&apos;s behalf — that path is deduplicated by uq_doc_page_subject instead.
    /// </summary>
    public string? CreatedIdempotencyKey { get; private set; }
}
