using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Attachment.Behaviour.cs.
namespace Tcms.Storage.Persistence;

/// <summary>
/// Polymorphic parent — the ONE place this schema knowingly gives up referential integrity. Six near-identical attachment tables is the worse trade.
/// </summary>
public sealed partial class Attachment : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Attachment()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string OwnerType { get; private set; }

    /// <summary>
    /// The owner of the kind owner_type names. For DRAFT it is the uploader&apos;s user id, until a save claims the file for an issue or a comment.
    /// </summary>
    public Guid OwnerId { get; private set; }

    public string StorageKey { get; private set; }

    public string Filename { get; private set; }

    public string ContentType { get; private set; }

    public long SizeBytes { get; private set; }

    public string? Checksum { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    /// <summary>
    /// The project of the owner, set at insert and never changed: what the storage sums group by.
    /// </summary>
    public Guid ProjectId { get; private set; }
}
