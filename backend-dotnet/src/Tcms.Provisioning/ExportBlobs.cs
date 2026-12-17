using Tcms.Storage;

namespace Tcms.Provisioning;

/// <summary>The bytes the exported rows name, and the reconciliation between the rows and the disk.</summary>
internal sealed class ExportBlobs(
    IAttachmentStore attachments, IReportStore reports, IRawReportStore rawReports, IBlobInventory inventory)
{
    private static readonly StorageRoot[] Roots = Enum.GetValues<StorageRoot>();

    /// <summary>
    /// Streams each named blob to <c>blobs/&lt;root&gt;/&lt;key&gt;</c>. The key is the path: an attachment's own filename is
    /// client-supplied and repeats, so it stays in the table dump. Two rows may name one key; the archive holds it once.
    /// </summary>
    public async Task<ExportedBlobs> WriteAsync(
        ExportArchiveWriter archive, IReadOnlyList<ExportBlobRef> refs, CancellationToken cancellationToken)
    {
        var written = Roots.ToDictionary(root => root, _ => new ExportManifest.BlobSummary(0, 0));
        var missing = new List<ExportManifest.MissingBlob>();
        foreach (var reference in refs.DistinctBy(reference => (reference.Root, reference.Key)))
        {
            await using var blob = Open(reference.Root, reference.Key);
            if (blob is null)
            {
                missing.Add(new ExportManifest.MissingBlob(reference.Table, reference.RowId, reference.Key));
                continue;
            }

            await archive.WriteAsync($"blobs/{reference.Root.Label()}/{reference.Key}", blob.Content, cancellationToken);
            var soFar = written[reference.Root];
            written[reference.Root] = new ExportManifest.BlobSummary(soFar.Files + 1, soFar.Bytes + blob.Size);
        }

        return new ExportedBlobs(Roots.ToDictionary(root => root.Label(), root => written[root]), missing);
    }

    /// <summary>
    /// Files under the company's prefix that no exported row names, which a job that crashed between its bytes and its row
    /// leaves. Listed and not archived: nothing can say whose data they are.
    /// </summary>
    public IReadOnlyList<ExportManifest.OrphanBlob> Orphans(Guid companyId, IReadOnlyList<ExportBlobRef> refs)
    {
        var named = refs.Select(reference => (reference.Root, reference.Key)).ToHashSet();
        return Roots
            .SelectMany(root => inventory.KeysUnder(root, companyId.ToString())
                .Where(key => !named.Contains((root, key)))
                .Select(key => new ExportManifest.OrphanBlob(root.Label(), key)))
            .ToList();
    }

    private StoredBlob? Open(StorageRoot root, string key) => root switch
    {
        StorageRoot.Evidence => attachments.Open(key),
        StorageRoot.Reports => reports.Open(key),
        StorageRoot.RawReports => rawReports.Open(key),
        _ => throw new ArgumentOutOfRangeException(nameof(root), root, "Not a storage root."),
    };
}
