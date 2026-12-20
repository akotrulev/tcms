namespace Tcms.Storage;

/// <summary>
/// Where the <b>verbatim CI upload</b> lives — the file a build posted, byte for byte, before this server understood
/// any of it. Not <see cref="IReportStore"/>, one letter apart on purpose: that holds what the product generated and
/// can regenerate, this holds what it received and can never reproduce.
/// </summary>
/// <remarks>
/// Losing it does not lose the results — <c>ingestion_job.raw_payload</c> keeps the parse — only the answer to "is
/// that what CI actually sent?". Nothing prunes it yet; retention is a policy nobody has set. The ingestion writes the
/// job row first and the bytes second, evidence's ordering for evidence's reason.
/// </remarks>
public interface IRawReportStore
{
    /// <summary>Writes <paramref name="bytes"/> under <paramref name="key"/>, replacing anything already stored there.</summary>
    Task PutAsync(string key, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken);

    /// <summary>The bytes, or null when the key names nothing. <b>The caller disposes it.</b></summary>
    StoredBlob? Open(string key);

    /// <summary>Removes the bytes. A key naming nothing is not an error — delete is idempotent.</summary>
    void Delete(string key);

    /// <summary>Whether anything is stored under <paramref name="key"/>.</summary>
    bool Exists(string key);
}
