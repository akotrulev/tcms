using Microsoft.Extensions.Options;

namespace Tcms.Storage.UnitTests;

[TestFixture]
public sealed class FilesystemBlobInventoryTests : TempRoot
{
    [Test]
    public async Task Should_ListOnlyTheNamedRoot_When_EachRootHoldsAFile()
    {
        var options = Options.Create(StorageServices.OptionsAt(Root));
        await new FilesystemAttachmentStore(options).PutAsync("acme/e", Bytes("x"), CancellationToken.None);
        await new FilesystemReportStore(options).PutAsync("acme/r", Bytes("x"), CancellationToken.None);
        await new FilesystemRawReportStore(options).PutAsync("acme/w", Bytes("x"), CancellationToken.None);

        var inventory = new FilesystemBlobInventory(options);

        Assert.Multiple(() =>
        {
            Assert.That(inventory.KeysUnder(StorageRoot.Evidence, "acme"), Is.EqualTo(new[] { "acme/e" }));
            Assert.That(inventory.KeysUnder(StorageRoot.Reports, "acme"), Is.EqualTo(new[] { "acme/r" }));
            Assert.That(inventory.KeysUnder(StorageRoot.RawReports, "acme"), Is.EqualTo(new[] { "acme/w" }));
            Assert.That(inventory.KeysUnder(StorageRoot.Evidence, "globex"), Is.Empty, "a company with no uploads is normal");
        });
    }

    [Test]
    public void Should_Refuse_When_TheRootIsNotAMember()
    {
        var inventory = new FilesystemBlobInventory(Options.Create(StorageServices.OptionsAt(Root)));

        Assert.That(() => inventory.KeysUnder((StorageRoot)99, "acme"), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
