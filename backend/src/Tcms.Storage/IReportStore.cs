namespace Tcms.Storage;

/// <summary>
/// Where generated report bytes live — <see cref="IAttachmentStore"/>'s shape for its reason, under a root of its
/// own. Regenerable from <c>execution_fact</c>, so losing them costs re-running jobs, not history.
/// </summary>
/// <remarks>
/// The ordering is the inverse of evidence's, and the caller's: the report runner writes bytes first and the row
/// second, because a report job already has a row naming the work, and the failure that matters is a completed job
/// whose download 404s. Neither port has an opinion.
/// </remarks>
public interface IReportStore
{
    /// <summary>Writes <paramref name="bytes"/> under <paramref name="key"/>, replacing anything already stored there.</summary>
    Task PutAsync(string key, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken);

    /// <summary>The bytes, or null when the key names nothing. <b>The caller disposes it.</b></summary>
    StoredBlob? Open(string key);

    /// <summary>
    /// The stored length without opening it, or null when the key names nothing. A page of a hundred jobs reads a
    /// hundred sizes; it must not open a hundred streams to do it.
    /// </summary>
    long? Size(string key);

    /// <summary>Removes the bytes. A key naming nothing is not an error — delete is idempotent.</summary>
    void Delete(string key);

    /// <summary>Whether anything is stored under <paramref name="key"/>.</summary>
    bool Exists(string key);
}
