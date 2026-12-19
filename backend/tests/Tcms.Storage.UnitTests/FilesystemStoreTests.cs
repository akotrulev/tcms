using Microsoft.Extensions.Options;

namespace Tcms.Storage.UnitTests;

/// <summary>
/// The three stores are delegating methods over <see cref="BlobRoot"/>, and delegation is right by inspection and
/// wrong by omission — so each is driven through its own port, proving it is rooted at its own option and names its
/// own kind (the Java <c>FilesystemBlobStoreTest.Adapters</c>).
/// </summary>
[TestFixture]
public sealed class FilesystemStoreTests : TempRoot
{
    private IOptions<StorageOptions> Configured => Options.Create(StorageServices.OptionsAt(Root));

    [Test]
    public async Task Should_WriteUnderTheEvidenceRoot_When_TheAttachmentStoreIsUsed()
    {
        var store = new FilesystemAttachmentStore(Configured);

        await store.PutAsync("k", Bytes("bytes"), CancellationToken.None);
        await using var blob = store.Open("k");

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(Root, "evidence", "k")), Is.True);
            Assert.That(store.Exists("k"), Is.True);
            Assert.That(blob?.Size, Is.EqualTo(5));
            Assert.That(store.Copy("k", "copy"), Is.True);
            Assert.That(store.Exists("copy"), Is.True);
        });
    }

    [Test]
    public async Task Should_RemoveTheBytes_When_TheAttachmentStoreDeletes()
    {
        var store = new FilesystemAttachmentStore(Configured);
        await store.PutAsync("k", Bytes("bytes"), CancellationToken.None);

        store.Delete("k");

        Assert.That(store.Exists("k"), Is.False);
    }

    [Test]
    public async Task Should_WriteUnderTheReportsRoot_When_TheReportStoreIsUsed()
    {
        var store = new FilesystemReportStore(Configured);

        await store.PutAsync("k", Bytes("bytes"), CancellationToken.None);
        await using var blob = store.Open("k");

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(Root, "reports", "k")), Is.True);
            Assert.That(store.Exists("k"), Is.True);
            Assert.That(store.Size("k"), Is.EqualTo(5));
            Assert.That(store.Size("absent"), Is.Null);
            Assert.That(blob?.Size, Is.EqualTo(5));
        });
    }

    [Test]
    public async Task Should_RemoveTheBytes_When_TheReportStoreDeletes()
    {
        var store = new FilesystemReportStore(Configured);
        await store.PutAsync("k", Bytes("bytes"), CancellationToken.None);

        store.Delete("k");

        Assert.That(store.Exists("k"), Is.False);
    }

    [Test]
    public async Task Should_WriteUnderTheRawReportsRoot_When_TheRawReportStoreIsUsed()
    {
        var store = new FilesystemRawReportStore(Configured);

        await store.PutAsync("k", Bytes("bytes"), CancellationToken.None);
        await using var blob = store.Open("k");

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(Root, "raw-reports", "k")), Is.True);
            Assert.That(store.Exists("k"), Is.True);
            Assert.That(blob?.Size, Is.EqualTo(5));
        });
    }

    [Test]
    public async Task Should_RemoveTheBytes_When_TheRawReportStoreDeletes()
    {
        var store = new FilesystemRawReportStore(Configured);
        await store.PutAsync("k", Bytes("bytes"), CancellationToken.None);

        store.Delete("k");

        Assert.That(store.Exists("k"), Is.False);
    }

    [Test]
    public void Should_NameEachStoresOwnKind_When_AKeyEscapes()
    {
        var options = Configured;

        Assert.Multiple(() =>
        {
            Assert.That(
                () => new FilesystemAttachmentStore(options).PutAsync("../x", Bytes("x"), CancellationToken.None),
                Throws.ArgumentException.With.Message.Contains("the evidence storage root"));
            Assert.That(
                () => new FilesystemReportStore(options).PutAsync("../x", Bytes("x"), CancellationToken.None),
                Throws.ArgumentException.With.Message.Contains("the report storage root"));
            Assert.That(
                () => new FilesystemRawReportStore(options).PutAsync("../x", Bytes("x"), CancellationToken.None),
                Throws.ArgumentException.With.Message.Contains("the raw report storage root"));
        });
    }
}
