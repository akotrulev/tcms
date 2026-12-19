using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Artifact.Behaviour.cs.
namespace Tcms.Documentation.Persistence;

/// <summary>
/// Four kinds, one register. Supporting REFERENCES (doc pages, URLs, reports) rather than only uploads is what keeps this from becoming a graveyard of outdated copies (plan §6n).
/// </summary>
public sealed partial class Artifact : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Artifact()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Scope { get; private set; }

    public Guid? ProjectId { get; private set; }

    public Guid? PlanId { get; private set; }

    public string Category { get; private set; }

    public string Kind { get; private set; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    public string Status { get; private set; }

    public Guid? SupersededById { get; private set; }

    public Guid? AttachmentId { get; private set; }

    public Guid? DocPageId { get; private set; }

    public string? ExternalUrl { get; private set; }

    public Guid? ReportArtifactId { get; private set; }

    /// <summary>
    /// Sign-off records: corrections supersede, never edit.
    /// </summary>
    public bool WriteOnce { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// The Idempotency-Key the create request carried, so a retry returns THIS artifact instead of registering a second one. It matters most on the multipart path: a retried upload duplicates the attachment row AND the blob, and the blob is the copy nobody sees. Opaque, client-supplied, write-once, never read as data. NULL for every artifact registered before V59 and for any caller that sends no key.
    /// </summary>
    public string? CreatedIdempotencyKey { get; private set; }
}
