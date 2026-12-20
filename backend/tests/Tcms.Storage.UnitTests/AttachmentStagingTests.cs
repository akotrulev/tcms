using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Tcms.Storage.UnitTests;

/// <summary>Plan 035 TP-030 and TP-056: an upload goes to disk as it arrives, under its key only when published, and leaves nothing otherwise.</summary>
[TestFixture]
public sealed class AttachmentStagingTests : TempRoot
{
    private const string Key = "company/owner/file";

    private string Evidence => Path.Combine(Root, "evidence");

    private string[] Files() => Directory.Exists(Evidence) ? Directory.GetFiles(Evidence, "*", SearchOption.AllDirectories) : [];

    private FilesystemAttachmentStore Store(IDiskSpace? disk = null) =>
        new(Options.Create(StorageServices.OptionsAt(Root)), disk ?? new FakeDisk(100, () => 100));

    /// <summary>A disk of 1,000,000 bytes with <paramref name="freeBefore"/> free, less whatever the evidence root now holds.</summary>
    private FakeDisk FillingDisk(long freeBefore) =>
        new(1_000_000, () => freeBefore - Files().Sum(file => new FileInfo(file).Length));

    private static MemoryStream Content(int length) => new(new byte[length]);

    [TestCase("abc", 3, "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")]
    [TestCase("", 0, "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855")]
    public async Task Should_ReportTheLengthAndLowercaseSha256_When_ContentIsStaged(string text, long length, string checksum)
    {
        using var content = new MemoryStream(Bytes(text));

        using var staged = await Store().PutStreamAsync(Key, content, CancellationToken.None);

        Assert.That(staged.Written, Is.EqualTo(new BlobFacts(length, checksum)));
    }

    [Test]
    public async Task Should_HoldNothingUnderTheKey_When_TheStagedBytesAreNotPublishedYet()
    {
        var store = Store();
        using var content = Content(10);

        using var staged = await store.PutStreamAsync(Key, content, CancellationToken.None);

        Assert.That(store.Exists(Key), Is.False);
    }

    [Test]
    public async Task Should_LeaveOnlyTheFileUnderItsKey_When_TheStagedBytesArePublished()
    {
        using var content = Content(10);
        using (var staged = await Store().PutStreamAsync(Key, content, CancellationToken.None))
        {
            staged.Publish();
        }

        Assert.That(Files(), Is.EqualTo(new[] { Path.Combine(Evidence, "company", "owner", "file") }));
    }

    [Test]
    public async Task Should_LeaveNoFile_When_TheStagedBytesAreDisposedUnpublished()
    {
        using var content = Content(10);
        var staged = await Store().PutStreamAsync(Key, content, CancellationToken.None);

        staged.Dispose();

        Assert.That(Files(), Is.Empty);
    }

    [Test]
    public async Task Should_FailAndLeaveNoTemporaryFile_When_TheKeyCannotTakeTheMove()
    {
        Directory.CreateDirectory(Path.Combine(Evidence, "company", "owner", "file"));
        using var content = Content(10);
        var staged = await Store().PutStreamAsync(Key, content, CancellationToken.None);

        Assert.That(staged.Publish, Throws.InstanceOf<IOException>().With.Message.EqualTo($"Could not store evidence bytes under {Key}."));
        staged.Dispose();
        Assert.That(Files(), Is.Empty);
    }

    [Test]
    public void Should_LeaveNoFile_When_TheContentFailsHalfWay()
    {
        using var content = new BrokenStream(new IOException("the client went away"));

        Assert.That(
            () => Store().PutStreamAsync(Key, content, CancellationToken.None),
            Throws.InstanceOf<IOException>().With.Message.EqualTo($"Could not store evidence bytes under {Key}."));
        Assert.That(Files(), Is.Empty);
    }

    [Test]
    public void Should_KeepTheFrameworksRefusal_When_TheBodyIsOverItsLimit()
    {
        using var content = new BrokenStream(new BadHttpRequestException("too large", StatusCodes.Status413PayloadTooLarge));

        Assert.That(
            () => Store().PutStreamAsync(Key, content, CancellationToken.None),
            Throws.InstanceOf<BadHttpRequestException>().With.Property(nameof(BadHttpRequestException.StatusCode)).EqualTo(413));
    }

    [Test]
    public void Should_LeaveNoFile_When_TheCallerCancels()
    {
        using var content = new BrokenStream(new OperationCanceledException());

        Assert.That(() => Store().PutStreamAsync(Key, content, CancellationToken.None), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(Files(), Is.Empty);
    }

    [Test]
    public void Should_RefuseTheKeyBeforeReading_When_ItEscapesTheRoot()
    {
        using var content = Content(10);

        Assert.That(() => Store().PutStreamAsync("../x", content, CancellationToken.None), Throws.ArgumentException);
        Assert.That(content.Position, Is.Zero);
    }

    [Test]
    public async Task Should_HaveEarlierChunksOnDisk_When_TheNextOneIsAskedFor()
    {
        var onDisk = new List<long>();
        using var content = new WatchedStream(3 * BlobRoot.ChunkBytes, () => onDisk.Add(Files().Sum(file => new FileInfo(file).Length)));

        using var staged = await Store().PutStreamAsync(Key, content, CancellationToken.None);

        Assert.That(onDisk, Is.EqualTo(new long[] { 0, BlobRoot.ChunkBytes, 2 * BlobRoot.ChunkBytes, 3 * BlobRoot.ChunkBytes }));
    }

    [Test]
    public async Task Should_TakeTheWrite_When_ItLeavesExactlyTheFloorFree()
    {
        using var content = Content(1_000);

        using var staged = await Store(FillingDisk(51_000)).PutStreamAsync(Key, content, CancellationToken.None);

        Assert.That(staged.Written.SizeBytes, Is.EqualTo(1_000));
    }

    [Test]
    public void Should_RefuseAndRemoveTheBytes_When_TheWriteHasLeftLessThanTheFloorFree()
    {
        using var content = Content(1_001);

        Assert.That(
            () => Store(FillingDisk(51_000)).PutStreamAsync(Key, content, CancellationToken.None),
            Throws.InstanceOf<DiskNearlyFullException>().With.Property(nameof(DiskNearlyFullException.TotalBytes)).EqualTo(1_000_000));
        Assert.That(Files(), Is.Empty);
    }

    /// <summary>A body that fails on its second read, after a first chunk has reached the disk.</summary>
    private sealed class BrokenStream(Exception failure) : MemoryStream(new byte[10])
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Position == 0 ? base.ReadAsync(buffer, cancellationToken) : throw failure;
    }

    /// <summary>A body that cannot say its length and calls <paramref name="onRead"/> before it hands out each chunk.</summary>
    private sealed class WatchedStream(int length, Action onRead) : MemoryStream(new byte[length])
    {
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            onRead();
            return base.ReadAsync(buffer, cancellationToken);
        }
    }
}
