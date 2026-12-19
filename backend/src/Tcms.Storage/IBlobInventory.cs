namespace Tcms.Storage;

/// <summary>
/// What keys exist under a prefix — <b>reconciliation, and nothing else</b>. A fourth type rather than a method on
/// the stores, so nothing in a request path holds it; its one caller is the operator export, asking which files
/// under a company's prefix no exported row names.
/// </summary>
/// <remarks><b>Never an authorization input.</b> A key returned here says nothing about who may read it; the row that names it does.</remarks>
public interface IBlobInventory
{
    /// <summary>
    /// Every key under <paramref name="prefix"/> in <paramref name="root"/>, sorted, so two runs agree. Empty when the
    /// prefix names nothing.
    /// </summary>
    IReadOnlyList<string> KeysUnder(StorageRoot root, string prefix);
}
