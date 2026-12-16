using Microsoft.Extensions.Options;

namespace Tcms.Storage;

/// <summary>
/// <see cref="IBlobInventory"/> over the three directories. It builds its own <see cref="BlobRoot"/>s from the same
/// options rather than reaching into the stores, so no store is ever looked up by a qualifier; building one again is
/// the same create-and-probe the stores make.
/// </summary>
internal sealed class FilesystemBlobInventory(IOptions<StorageOptions> options) : IBlobInventory
{
    private readonly BlobRoot evidence = new(options.Value.Evidence.Root, "evidence");
    private readonly BlobRoot reports = new(options.Value.Reports.Root, "report");
    private readonly BlobRoot rawReports = new(options.Value.RawReports.Root, "raw report");

    public IReadOnlyList<string> KeysUnder(StorageRoot root, string prefix) => root switch
    {
        StorageRoot.Evidence => evidence.List(prefix),
        StorageRoot.Reports => reports.List(prefix),
        StorageRoot.RawReports => rawReports.List(prefix),
        _ => throw new ArgumentOutOfRangeException(nameof(root), root, "Not a storage root."),
    };
}
