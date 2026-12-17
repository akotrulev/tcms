using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Tcms.Provisioning;

/// <summary>
/// The archive's entries, every one stamped with the export's instant: two exports of an unchanged company differ only in
/// that timestamp, and a diff is how somebody proves an export is complete. Everything is streamed.
/// </summary>
internal sealed class ExportArchiveWriter : IAsyncDisposable
{
    private readonly ZipArchive zip;
    private readonly DateTimeOffset exportedAt;

    private ExportArchiveWriter(ZipArchive zip, DateTimeOffset exportedAt)
    {
        this.zip = zip;
        this.exportedAt = exportedAt;
    }

    /// <param name="output">Where the archive goes; left open.</param>
    public static async Task<ExportArchiveWriter> CreateAsync(
        Stream output, DateTimeOffset exportedAt, CancellationToken cancellationToken) =>
        new(
            await ZipArchive.CreateAsync(output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellationToken),
            exportedAt);

    /// <summary>
    /// <c>tables/&lt;name&gt;.jsonl</c>, one row per line. Lines rather than CSV: NULL and the empty string are different
    /// values, and the JSONB columns nest.
    /// </summary>
    public async Task<ExportManifest.TableEntry> WriteTableAsync(
        string table, IAsyncEnumerable<string> rows, IReadOnlyList<string> redacted, CancellationToken cancellationToken)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var count = 0L;
        await using var entry = await OpenEntryAsync($"tables/{table}.jsonl", cancellationToken);
        await foreach (var row in rows.WithCancellation(cancellationToken))
        {
            var line = Encoding.UTF8.GetBytes($"{row}\n");
            digest.AppendData(line);
            await entry.WriteAsync(line, cancellationToken);
            count++;
        }

        return new ExportManifest.TableEntry(table, count, Convert.ToHexStringLower(digest.GetHashAndReset()), redacted);
    }

    public async Task WriteAsync(string name, Stream content, CancellationToken cancellationToken)
    {
        await using var entry = await OpenEntryAsync(name, cancellationToken);
        await content.CopyToAsync(entry, cancellationToken);
    }

    public async Task WriteAsync(string name, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        await using var entry = await OpenEntryAsync(name, cancellationToken);
        await entry.WriteAsync(content, cancellationToken);
    }

    public ValueTask DisposeAsync() => zip.DisposeAsync();

    private Task<Stream> OpenEntryAsync(string name, CancellationToken cancellationToken)
    {
        var entry = zip.CreateEntry(name);
        entry.LastWriteTime = exportedAt;
        return entry.OpenAsync(cancellationToken);
    }
}
