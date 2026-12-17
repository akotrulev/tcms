using System.IO.Compression;
using System.Text;
using NSubstitute;
using Tcms.Storage;

namespace Tcms.Provisioning.UnitTests;

/// <summary>Bytes into the archive, and the two reconciliations: rows without bytes and bytes without rows.</summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class ExportBlobsTests
{
    private static readonly Guid CompanyId = new("7d000000-0000-4000-8000-000000000001");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 8, 0, 0, TimeSpan.Zero);

    private readonly IAttachmentStore attachments = Substitute.For<IAttachmentStore>();
    private readonly IReportStore reports = Substitute.For<IReportStore>();
    private readonly IRawReportStore rawReports = Substitute.For<IRawReportStore>();
    private readonly IBlobInventory inventory = Substitute.For<IBlobInventory>();

    [Test]
    public async Task Should_FileEachBlobUnderItsOwnRoot_When_EveryRowHasItsBytes()
    {
        attachments.Open("a").Returns(_ => Blob("evidence"));
        reports.Open("r").Returns(_ => Blob("report"));
        rawReports.Open("x").Returns(_ => Blob("raw"));

        var (written, entries) = await WriteAsync(
            new(StorageRoot.Evidence, "attachment", "1", "a"),
            new(StorageRoot.Reports, "report_artifact", "2", "r"),
            new(StorageRoot.RawReports, "ingestion_job", "3", "x"));

        Assert.Multiple(() =>
        {
            Assert.That(entries, Is.EqualTo(new[] { "blobs/evidence/a=evidence", "blobs/reports/r=report", "blobs/raw-reports/x=raw" }));
            Assert.That(written.Missing, Is.Empty);
            Assert.That(written.Roots["evidence"], Is.EqualTo(new ExportManifest.BlobSummary(1, 8)));
        });
    }

    [Test]
    public async Task Should_ArchiveTheBytesOnce_When_TwoRowsNameOneKey()
    {
        attachments.Open("a").Returns(_ => Blob("evidence"));

        var (written, entries) = await WriteAsync(
            new(StorageRoot.Evidence, "attachment", "1", "a"), new(StorageRoot.Evidence, "attachment", "2", "a"));

        Assert.Multiple(() =>
        {
            Assert.That(entries, Has.Count.EqualTo(1));
            Assert.That(written.Roots["evidence"].Files, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_NameTheRow_When_ItsBytesAreGone()
    {
        attachments.Open("gone").Returns((StoredBlob?)null);

        var (written, entries) = await WriteAsync(new ExportBlobRef(StorageRoot.Evidence, "attachment", "1", "gone"));

        Assert.Multiple(() =>
        {
            Assert.That(written.Missing, Is.EqualTo(new[] { new ExportManifest.MissingBlob("attachment", "1", "gone") }));
            Assert.That(entries, Is.Empty);
        });
    }

    [Test]
    public void Should_ListOnlyTheFilesNoRowNamesInThatRoot_When_TheDiskIsReconciled()
    {
        inventory.KeysUnder(StorageRoot.Evidence, CompanyId.ToString()).Returns(["named", "stray"]);
        inventory.KeysUnder(StorageRoot.Reports, CompanyId.ToString()).Returns(["named"]);
        inventory.KeysUnder(StorageRoot.RawReports, CompanyId.ToString()).Returns([]);

        var orphans = Blobs().Orphans(CompanyId, [new(StorageRoot.Evidence, "attachment", "1", "named")]);

        Assert.That(orphans, Is.EqualTo(new ExportManifest.OrphanBlob[] { new("evidence", "stray"), new("reports", "named") }));
    }

    private static StoredBlob Blob(string content) => new(new MemoryStream(Encoding.UTF8.GetBytes(content)), content.Length);

    private ExportBlobs Blobs() => new(attachments, reports, rawReports, inventory);

    private async Task<(ExportedBlobs Written, IReadOnlyList<string> Entries)> WriteAsync(params ExportBlobRef[] refs)
    {
        using var output = new MemoryStream();
        ExportedBlobs written;
        await using (var archive = await ExportArchiveWriter.CreateAsync(output, Now, CancellationToken.None))
        {
            written = await Blobs().WriteAsync(archive, refs, CancellationToken.None);
        }

        return (written, await ZipEntries.ReadAsync(output));
    }
}
