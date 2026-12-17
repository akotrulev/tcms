using System.IO.Compression;
using System.Text;

namespace Tcms.Provisioning.UnitTests;

/// <summary>An archive read back as <c>name=text</c>, in entry order.</summary>
internal static class ZipEntries
{
    public static async Task<IReadOnlyList<string>> ReadAsync(MemoryStream archive)
    {
        archive.Position = 0;
        await using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
        var entries = new List<string>();
        foreach (var entry in zip.Entries)
        {
            using var reader = new StreamReader(await entry.OpenAsync(CancellationToken.None), Encoding.UTF8);
            entries.Add($"{entry.FullName}={await reader.ReadToEndAsync()}");
        }

        return entries;
    }
}
