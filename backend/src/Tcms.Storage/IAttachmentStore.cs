namespace Tcms.Storage;

/// <summary>
/// Where attachment bytes live — the port, so an object-store adapter is additive. Five methods over an opaque key
/// and nothing else: what a caller may reach is a database question, answered before any of these is called, and a
/// store that could list a company's files would be one refactor from being the place that decides.
/// </summary>
/// <remarks>
/// <para>Not transactional, and cannot be: a file does not roll back with the row that names it. An upload is staged, its
/// row written, and the staged bytes moved under the key before that transaction commits, so a failed insert leaves no
/// bytes and a failed move leaves no row.</para>
/// <para>A separate type from <see cref="IReportStore"/> and <see cref="IRawReportStore"/>, so handing evidence to
/// the wrong root is a compile error rather than a screenshot filed under reports.</para>
/// </remarks>
public interface IAttachmentStore
{
    /// <summary>
    /// Writes <paramref name="content"/> beside <paramref name="key"/> while hashing it, one chunk in memory at a time. Nothing
    /// is under the key until the answer is published.
    /// </summary>
    /// <exception cref="DiskNearlyFullException">The write left the disk under its floor; the bytes are removed.</exception>
    Task<StagedBlob> PutStreamAsync(string key, Stream content, CancellationToken cancellationToken);

    /// <summary>The bytes, or null when the key names nothing. <b>The caller disposes it.</b></summary>
    StoredBlob? Open(string key);

    /// <summary>Removes the bytes. A key naming nothing is not an error — delete is idempotent.</summary>
    void Delete(string key);

    /// <summary>Whether anything is stored under <paramref name="key"/>.</summary>
    bool Exists(string key);

    /// <summary>
    /// Duplicates <paramref name="from"/>'s bytes under <paramref name="to"/> for a clone; false when there is nothing
    /// to copy — the orphan the rows-first ordering produces, which the caller skips rather than fails on. A copy,
    /// not a shared key, so deleting either leaves the other.
    /// </summary>
    bool Copy(string from, string to);
}
