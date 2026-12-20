using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Storage.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Storage.UnitTests;

/// <summary><c>AddTcmsStorage()</c> beside the tenancy registration, over configuration as the host reads it.</summary>
[TestFixture]
public sealed class StorageRegistrationTests : TempRoot
{
    [Test]
    public void Should_BindEachRootFromItsKey_When_TheRootsAreConfigured()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));

        var options = provider.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Multiple(() =>
        {
            Assert.That(options.Evidence.Root, Is.EqualTo(Path.Combine(Root, "evidence")));
            Assert.That(options.Reports.Root, Is.EqualTo(Path.Combine(Root, "reports")));
            Assert.That(options.RawReports.Root, Is.EqualTo(Path.Combine(Root, "raw-reports")));
        });
    }

    [Test]
    public async Task Should_ResolveEveryStoreOverItsOwnRoot_When_TheModuleIsRegistered()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));

        await provider.GetRequiredService<IAttachmentStore>().PutAsync("e", Bytes("x"), CancellationToken.None);
        await provider.GetRequiredService<IReportStore>().PutAsync("r", Bytes("x"), CancellationToken.None);
        await provider.GetRequiredService<IRawReportStore>().PutAsync("w", Bytes("x"), CancellationToken.None);
        var inventory = provider.GetRequiredService<IBlobInventory>();

        Assert.Multiple(() =>
        {
            Assert.That(inventory.KeysUnder(StorageRoot.Evidence, ""), Is.EqualTo(new[] { "e" }));
            Assert.That(inventory.KeysUnder(StorageRoot.Reports, ""), Is.EqualTo(new[] { "r" }));
            Assert.That(inventory.KeysUnder(StorageRoot.RawReports, ""), Is.EqualTo(new[] { "w" }));
        });
    }

    [Test]
    public void Should_ReadTheDiskTheEvidenceRootIsOn_When_TheModuleIsRegistered()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));
        provider.GetRequiredService<IAttachmentStore>();

        var disk = provider.GetRequiredService<IDiskSpace>();

        Assert.Multiple(() =>
        {
            Assert.That(disk.TotalBytes, Is.EqualTo(new DriveInfo(Root).TotalSize));
            Assert.That(disk.FreeBytes, Is.InRange(1, disk.TotalBytes));
        });
    }

    [Test]
    public void Should_GiveEachScopeItsOwnUsageReader_When_TheModuleIsRegistered()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        Assert.That(second.ServiceProvider.GetRequiredService<StorageUsage>(), Is.Not.SameAs(first.ServiceProvider.GetRequiredService<StorageUsage>()));
    }

    [Test]
    public void Should_RefuseTheOptions_When_ALimitIsConfiguredWrong()
    {
        var settings = StorageServices.Roots(Root);
        settings["Storage:MaxRequestBytes"] = "1024";
        using var provider = StorageServices.Build(settings);

        Assert.That(
            () => provider.GetRequiredService<IOptions<StorageOptions>>().Value,
            Throws.InstanceOf<OptionsValidationException>().With.Message.Contains("Storage:MaxRequestBytes"));
    }

    [Test]
    public void Should_MapTheAttachmentTable_When_TheModuleIsRegistered()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));
        using var scope = provider.CreateScope();

        var entity = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.FindEntityType(typeof(Attachment));

        Assert.That(entity?.GetTableName(), Is.EqualTo("attachment"));
    }
}
