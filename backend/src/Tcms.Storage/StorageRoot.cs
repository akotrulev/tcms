namespace Tcms.Storage;

/// <summary>
/// Which of the three blob roots a key lives under — the Java <c>BlobRoot</c> enum. It names roots, never bytes:
/// its one consumer is <see cref="IBlobInventory"/>, so a wrong member yields a wrong listing and never a misplaced
/// file. That is why it is acceptable where a store qualifier is not; the stores stay three types.
/// </summary>
/// <remarks>Renamed from the Java <c>BlobRoot</c> because <see cref="BlobRoot"/> is the directory itself (plan 025 D37).</remarks>
public enum StorageRoot
{
    /// <summary>Attachments — evidence, spec extracts, page images, <c>FILE</c> artifacts.</summary>
    Evidence,

    /// <summary>Reports this product generated and could regenerate from <c>execution_fact</c>.</summary>
    Reports,

    /// <summary>The verbatim file CI sent, which nothing can reproduce.</summary>
    RawReports,
}
