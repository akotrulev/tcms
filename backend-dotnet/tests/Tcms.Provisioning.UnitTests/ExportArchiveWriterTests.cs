using System.Text.Json;

namespace Tcms.Provisioning.UnitTests;

[TestFixture]
public sealed class ExportArchiveWriterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 8, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Should_WriteOneLinePerRowAndDigestExactlyThoseBytes_When_ATableIsWritten()
    {
        using var output = new MemoryStream();
        ExportManifest.TableEntry entry;
        await using (var archive = await ExportArchiveWriter.CreateAsync(output, Now, CancellationToken.None))
        {
            entry = await archive.WriteTableAsync("suite", Rows("{\"a\":1}", "{\"a\":\"é\"}"), ["secret"], CancellationToken.None);
        }

        var entries = await ZipEntries.ReadAsync(output);
        Assert.Multiple(() =>
        {
            Assert.That(entries, Is.EqualTo(new[] { "tables/suite.jsonl={\"a\":1}\n{\"a\":\"é\"}\n" }));
            Assert.That((entry.Name, entry.Rows), Is.EqualTo(("suite", 2L)));
            Assert.That(entry.Sha256, Is.EqualTo("9a6dbb4f1278fabf1c8975efd18781606ab7c68835438e29d4a3eaf65db4ca22"),
                "sha256sum of the entry's bytes, which is how a reader checks it");
            Assert.That(entry.RedactedColumns, Is.EqualTo(new[] { "secret" }));
        });
    }

    [Test]
    public async Task Should_ProduceTheSameBytes_When_WrittenTwiceAtOneInstant()
    {
        var first = await ArchiveBytesAsync();
        var second = await ArchiveBytesAsync();

        Assert.That(second, Is.EqualTo(first), "a diff is how an export is proved complete");
    }

    [Test]
    public void Should_WriteTheJavasFieldNames_When_TheManifestIsSerialized()
    {
        var manifest = new ExportManifest(
            1,
            "2026-12-17T08:00:00Z",
            "15",
            new("id", "acme", "Acme", "ACTIVE"),
            [],
            [],
            new Dictionary<string, ExportManifest.BlobSummary> { ["raw-reports"] = new(0, 0) },
            [],
            [],
            new Dictionary<string, long> { ["case_status"] = 7 },
            "no writer in this build",
            true);

        using var json = JsonDocument.Parse(manifest.ToJson());

        Assert.Multiple(() =>
        {
            Assert.That(json.RootElement.EnumerateObject().Select(property => property.Name), Is.EqualTo(new[]
            {
                "formatVersion", "exportedAt", "schemaVersion", "company", "tables", "excludedTables", "blobs", "missingBlobs",
                "orphanBlobs", "sentinels", "logoBlob", "complete",
            }));
            Assert.That(json.RootElement.GetProperty("sentinels").GetProperty("case_status").GetInt64(), Is.EqualTo(7));
        });
    }

    private static async Task<byte[]> ArchiveBytesAsync()
    {
        using var output = new MemoryStream();
        await using (var archive = await ExportArchiveWriter.CreateAsync(output, Now, CancellationToken.None))
        {
            await archive.WriteAsync("README.txt", "hello"u8.ToArray(), CancellationToken.None);
        }

        return output.ToArray();
    }

    private static async IAsyncEnumerable<string> Rows(params string[] rows)
    {
        foreach (var row in rows)
        {
            await Task.Yield();
            yield return row;
        }
    }
}
