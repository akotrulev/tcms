using Microsoft.EntityFrameworkCore;
using Tcms.Storage;
using Tcms.Storage.Persistence;
using Tcms.Tenancy.Persistence;
using ArtifactRow = Tcms.Documentation.Persistence.Artifact;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;

namespace Tcms.Documentation.Artifacts;

/// <summary>The files behind <c>FILE</c> artifacts — the Java <c>ArtifactFiles</c>.</summary>
internal sealed class ArtifactFiles(TcmsDbContext db)
{
    /// <summary>Keyed by artifact id, in one read; an artifact with no file is absent.</summary>
    public async Task<IReadOnlyDictionary<Guid, AttachmentRow>> ForArtifactsAsync(
        IReadOnlyList<ArtifactRow> artifacts, CancellationToken cancellationToken)
    {
        Guid[] holders = [.. artifacts.Where(artifact => artifact.AttachmentId is not null).Select(artifact => artifact.Id)];
        if (holders.Length == 0)
        {
            return new Dictionary<Guid, AttachmentRow>();
        }

        var rows = await db.Set<AttachmentRow>().AsNoTracking()
            .OwnedBy(AttachmentOwner.Artifact, holders)
            .ToListAsync(cancellationToken);
        var attached = artifacts.ToDictionary(artifact => artifact.Id, artifact => artifact.AttachmentId);
        return rows.Where(row => attached[row.OwnerId] == row.Id).ToDictionary(row => row.OwnerId);
    }

    /// <summary>The artifact's file, tracked, or null.</summary>
    public async Task<AttachmentRow?> ForArtifactAsync(ArtifactRow artifact, CancellationToken cancellationToken) =>
        artifact.AttachmentId is { } attachmentId
            ? await db.Set<AttachmentRow>()
                .OwnedById(AttachmentOwner.Artifact, artifact.Id, attachmentId)
                .SingleOrDefaultAsync(cancellationToken)
            : null;
}
