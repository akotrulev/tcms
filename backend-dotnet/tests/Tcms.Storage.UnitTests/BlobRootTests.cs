namespace Tcms.Storage.UnitTests;

/// <summary>
/// The one class that turns a key into a file, so its refusals are the ones a traversal attempt meets — ported from
/// the Java <c>FilesystemBlobStoreTest</c>, with no host and no database: a function from a key to a path, tested
/// where it refuses.
/// </summary>
[TestFixture]
public sealed class BlobRootTests : TempRoot
{
    private const string Key = "0193f000-0000-7000-8000-00000000c001/0193f000-0000-7000-8000-0000000000e1/0193f000-0000-7000-8000-0000000000f1";

    private BlobRoot Evidence() => new(Root, "evidence");

    [Test]
    public async Task Should_ReturnTheSameBytes_When_AKeyIsWrittenThenOpened()
    {
        var root = Evidence();
        await root.PutAsync(Key, Bytes("a screenshot"), CancellationToken.None);

        await using var blob = root.Open(Key);

        Assert.That(blob, Is.Not.Null);
        using var copy = new MemoryStream();
        await blob.Content.CopyToAsync(copy);
        Assert.Multiple(() =>
        {
            Assert.That(blob.Size, Is.EqualTo(12));
            Assert.That(copy.ToArray(), Is.EqualTo(Bytes("a screenshot")));
        });
    }

    [Test]
    public async Task Should_ReplaceTheBytes_When_AKeyIsWrittenTwice()
    {
        var root = Evidence();
        await root.PutAsync(Key, Bytes("first, longer"), CancellationToken.None);
        await root.PutAsync(Key, Bytes("second"), CancellationToken.None);

        Assert.That(root.Size(Key), Is.EqualTo(6));
    }

    [Test]
    public async Task Should_RemoveTheBytes_When_AKeyIsDeleted()
    {
        var root = Evidence();
        await root.PutAsync(Key, Bytes("x"), CancellationToken.None);

        root.Delete(Key);

        Assert.That(root.Exists(Key), Is.False);
    }

    [Test]
    public void Should_AnswerAbsent_When_NothingWasWrittenUnderTheKey()
    {
        var root = Evidence();

        Assert.Multiple(() =>
        {
            Assert.That(root.Exists(Key), Is.False);
            Assert.That(root.Open(Key), Is.Null);
            Assert.That(root.Size(Key), Is.Null);
            Assert.That(() => root.Delete(Key), Throws.Nothing, "a retried delete finds nothing and is not an error");
        });
    }

    [Test]
    public void Should_AnswerAbsent_When_TheKeyNamesADirectory()
    {
        var root = Evidence();
        Directory.CreateDirectory(Path.Combine(Root, "a-directory"));

        Assert.Multiple(() =>
        {
            Assert.That(root.Exists("a-directory"), Is.False);
            Assert.That(root.Open("a-directory"), Is.Null);
            Assert.That(root.Size(""), Is.Null, "the empty key is the root itself");
        });
    }

    [TestCase("../escaped")]
    [TestCase("../../etc/passwd")]
    [TestCase("a/../../escaped")]
    [TestCase("/etc/passwd")]
    [TestCase("a/b/../../../escaped")]
    public void Should_RefuseTheKey_When_ItResolvesOutsideTheRoot(string key)
    {
        var root = Evidence();

        Assert.That(
            () => root.PutAsync(key, Bytes("x"), CancellationToken.None),
            Throws.ArgumentException.With.Message.Contains("outside the evidence storage root"));
    }

    [Test]
    public void Should_RefuseTheKey_When_ItNamesASiblingWhoseNameStartsLikeTheRoot()
    {
        var root = Evidence();
        var sibling = $"../{Path.GetFileName(Root)}-sibling/x";

        Assert.That(() => root.Exists(sibling), Throws.ArgumentException);
    }

    [Test]
    public void Should_RefuseTheKeyOnEveryOperation_When_ItEscapes()
    {
        var root = Evidence();

        Assert.Multiple(() =>
        {
            Assert.That(() => root.Open("../escaped"), Throws.ArgumentException);
            Assert.That(() => root.Size("../escaped"), Throws.ArgumentException);
            Assert.That(() => root.Delete("../escaped"), Throws.ArgumentException);
            Assert.That(() => root.Exists("../escaped"), Throws.ArgumentException);
            Assert.That(() => root.List("../escaped"), Throws.ArgumentException);
        });
    }

    [Test]
    public void Should_KeepTheKeyInside_When_ItClimbsAndComesBackIn()
    {
        var root = Evidence();

        Assert.That(root.Resolve("a/../b"), Is.EqualTo(Path.Combine(root.RootPath, "b")));
    }

    [TestCase("evidence")]
    [TestCase("report")]
    [TestCase("raw report")]
    public void Should_NameTheKind_When_ARefusalIsReported(string kind)
    {
        var root = new BlobRoot(Root, kind);

        Assert.That(() => root.Open(".."), Throws.ArgumentException.With.Message.Contains($"the {kind} storage root"));
    }

    [Test]
    public async Task Should_DuplicateTheBytesAndKeepTheSource_When_AKeyIsCopied()
    {
        var root = Evidence();
        await root.PutAsync("a/from", Bytes("the spec"), CancellationToken.None);

        var copied = root.Copy("a/from", "b/to");
        root.Delete("b/to");

        Assert.Multiple(() =>
        {
            Assert.That(copied, Is.True);
            Assert.That(root.Exists("a/from"), Is.True, "deleting the copy must leave the source");
        });
    }

    [Test]
    public async Task Should_CopyTheContent_When_TheDestinationAlreadyHoldsBytes()
    {
        var root = Evidence();
        await root.PutAsync("from", Bytes("new"), CancellationToken.None);
        await root.PutAsync("to", Bytes("old and longer"), CancellationToken.None);

        root.Copy("from", "to");

        Assert.That(root.Size("to"), Is.EqualTo(3));
    }

    [Test]
    public void Should_AnswerFalseAndWriteNothing_When_TheCopySourceIsAbsent()
    {
        var root = Evidence();

        Assert.Multiple(() =>
        {
            Assert.That(root.Copy("absent", "to"), Is.False);
            Assert.That(root.Exists("to"), Is.False);
        });
    }

    [Test]
    public async Task Should_RefuseTheCopy_When_EitherKeyEscapes()
    {
        var root = Evidence();
        await root.PutAsync("source", Bytes("x"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(() => root.Copy("../escaped", "source"), Throws.ArgumentException);
            Assert.That(() => root.Copy("source", "../escaped"), Throws.ArgumentException, "the end that writes");
        });
    }

    [Test]
    public async Task Should_ListEveryKeySortedWithSlashes_When_APrefixHoldsFiles()
    {
        var root = Evidence();
        await root.PutAsync("acme/b/2", Bytes("x"), CancellationToken.None);
        await root.PutAsync("acme/a/1", Bytes("x"), CancellationToken.None);
        await root.PutAsync("acme/a/0", Bytes("x"), CancellationToken.None);
        await root.PutAsync("globex/a/1", Bytes("x"), CancellationToken.None);

        Assert.That(root.List("acme"), Is.EqualTo(new[] { "acme/a/0", "acme/a/1", "acme/b/2" }));
    }

    [Test]
    public void Should_ListNothing_When_ThePrefixNamesNoDirectory()
    {
        Assert.That(Evidence().List("never-uploaded"), Is.Empty);
    }

    [Test]
    public void Should_WrapTheFailureWithTheKind_When_AWriteCannotCreateItsDirectory()
    {
        var root = Evidence();
        File.WriteAllText(Path.Combine(Root, "a-file"), "x");

        Assert.That(
            () => root.PutAsync("a-file/below", Bytes("x"), CancellationToken.None),
            Throws.InstanceOf<IOException>().With.Message.EqualTo("Could not store evidence bytes under a-file/below."));
    }

    [Test]
    public async Task Should_WrapTheFailureWithTheKind_When_ACopyCannotCreateItsDirectory()
    {
        var root = Evidence();
        await root.PutAsync("source", Bytes("x"), CancellationToken.None);

        Assert.That(
            () => root.Copy("source", "source/below"),
            Throws.InstanceOf<IOException>().With.Message.EqualTo("Could not copy evidence bytes from source to source/below."));
    }

    [Test]
    public async Task Should_WrapTheFailure_When_AStoredFileCannotBeRead()
    {
        var root = Evidence();
        await root.PutAsync("locked", Bytes("x"), CancellationToken.None);
        Lock(Path.Combine(Root, "locked"), unreadable: true);

        Assert.That(() => root.Open("locked"), Throws.InstanceOf<IOException>().With.Message.Contains("Could not read evidence"));
    }

    [Test]
    public async Task Should_WrapTheFailure_When_TheDirectoryRefusesTheWrite()
    {
        var root = Evidence();
        await root.PutAsync("shut/kept", Bytes("x"), CancellationToken.None);
        Lock(Path.Combine(Root, "shut"));

        Assert.Multiple(() =>
        {
            Assert.That(
                () => root.PutAsync("shut/new", Bytes("x"), CancellationToken.None),
                Throws.InstanceOf<IOException>().With.Message.Contains("Could not store evidence"));
            Assert.That(() => root.Delete("shut/kept"), Throws.InstanceOf<IOException>().With.Message.Contains("Could not delete evidence"));
        });
    }

    [Test]
    public void Should_CreateTheRoot_When_ItDoesNotExistYet()
    {
        var fresh = Path.Combine(Root, "made-on-demand", "deeper");

        var root = new BlobRoot(fresh, "evidence");

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(fresh), Is.True, "absent is not unusable: a first boot on a fresh volume");
            Assert.That(Directory.EnumerateFileSystemEntries(fresh), Is.Empty, "the write probe leaves nothing behind");
            Assert.That(root.RootPath, Is.EqualTo(fresh));
        });
    }

    [Test]
    public void Should_TrimTheTrailingSeparator_When_TheRootIsConfiguredWithOne()
    {
        var root = new BlobRoot(Root + Path.DirectorySeparatorChar, "evidence");

        Assert.That(root.Resolve("x"), Is.EqualTo(Path.Combine(Root, "x")));
    }

    [Test]
    public void Should_RefuseAtConstructionNamingThePathAndTheFix_When_TheRootCannotBeCreated()
    {
        File.WriteAllText(Path.Combine(Root, "not-a-directory"), "x");
        var impossible = Path.Combine(Root, "not-a-directory", "blobs");

        Assert.That(
            () => new BlobRoot(impossible, "evidence"),
            Throws.InvalidOperationException
                .With.Message.StartsWith($"The evidence storage root {impossible} could not be created.")
                .And.Message.Contains("chown -R 10001:10001"));
    }

    [Test]
    public void Should_RefuseAtConstruction_When_TheRootExistsButIsNotWritable()
    {
        var shut = Directory.CreateDirectory(Path.Combine(Root, "shut")).FullName;
        Lock(shut);

        Assert.That(
            () => new BlobRoot(shut, "report"),
            Throws.InvalidOperationException.With.Message.StartsWith($"The report storage root {shut} exists but is not writable."));
    }

    [Test]
    public void Should_RefuseAtConstruction_When_TheRootsParentRefusesTheCreate()
    {
        var shut = Directory.CreateDirectory(Path.Combine(Root, "shut")).FullName;
        Lock(shut);

        Assert.That(
            () => new BlobRoot(Path.Combine(shut, "blobs"), "evidence"),
            Throws.InvalidOperationException.With.Message.Contains("could not be created"));
    }
}
