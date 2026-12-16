using System.Security.Cryptography;
using Tcms.Http;

namespace Tcms.Storage;

/// <summary>
/// A validated upload, so nothing downstream re-decides what a filename or a content type is. Shared by every
/// attachment owner's writer: a filename sanitizer written four times is four answers to "what is a filename".
/// </summary>
/// <remarks>
/// The filename is reduced on the way in and was already harmless: it is stored in a column and echoed in
/// <c>Content-Disposition</c>, and never becomes part of a storage key — <see cref="Key"/> builds those from
/// server-made ids. It is reduced anyway, because a client string that looks like a path invites the next reader
/// to use it as one.
/// </remarks>
public sealed record BlobUpload(string Filename, string ContentType, long SizeBytes, ReadOnlyMemory<byte> Bytes)
{
    private const string Fallback = "attachment";

    /// <summary>
    /// SHA-256 of the bytes, lowercase hex, for <c>attachment.checksum</c>. Nothing verifies it yet; it is recorded
    /// because it can only be computed while the bytes are in hand.
    /// </summary>
    public string Checksum() => Convert.ToHexStringLower(SHA256.HashData(Bytes.Span));

    /// <summary>
    /// Where one file's bytes live: <c>company/owner/file</c>, <b>every segment an id this server produced</b> — the
    /// whole traversal defence, since nothing the client sent appears. The company leads, so a per-company sweep is a
    /// subtree; the owner id needs no type beside it, because ids do not collide across owners. The only place a key
    /// is built; the stores treat one as opaque.
    /// </summary>
    public static string Key(Guid companyId, Guid ownerId, IIdGenerator ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return $"{companyId}/{ownerId}/{ids.NewId()}";
    }

    /// <summary>
    /// The last segment of whatever the client called the file, under either separator — a Windows client sends
    /// backslashes, and splitting on <c>/</c> alone keeps <c>..\..\passwd</c> whole — or <c>attachment</c> when
    /// nothing usable is left. Generic, not "evidence": a case's unnamed file is not evidence.
    /// </summary>
    public static string SanitizeFilename(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Fallback;
        }

        var unified = raw.Replace('\\', '/');
        var tail = unified[(unified.LastIndexOf('/') + 1)..].Trim();
        return tail.Length == 0 ? Fallback : tail;
    }

    /// <summary>
    /// The filename as it may appear in a <c>Content-Disposition</c> header: the one client string that reaches a
    /// response header, where a line break is a second header and a quote ends the quoted value early.
    /// </summary>
    public static string HeaderSafeFilename(string filename)
    {
        ArgumentNullException.ThrowIfNull(filename);
        return filename.Replace('"', '_').Replace('\\', '_').Replace('\r', '_').Replace('\n', '_');
    }
}
