using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tcms.Storage.UnitTests;

/// <summary>The probe that moves 025 D37's check from a store's first resolution to the host's start (plan 027 D8).</summary>
[TestFixture]
public sealed class StorageRootProbeTests : TempRoot
{
    private static IHostedService ProbeOf(ServiceProvider provider) => provider.GetServices<IHostedService>().OfType<StorageRootProbe>().Single();

    [Test]
    public void Should_RegisterTheProbeAsAHostedService_When_TheModuleIsRegistered()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));

        Assert.That(provider.GetServices<IHostedService>(), Has.One.InstanceOf<StorageRootProbe>());
    }

    [Test]
    public async Task Should_CreateEveryRootAtStart_When_TheRootsAreMissingButCreatable()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));

        await ProbeOf(provider).StartAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(Directory.Exists(Path.Combine(Root, "evidence")), Is.True);
            Assert.That(Directory.Exists(Path.Combine(Root, "reports")), Is.True);
            Assert.That(Directory.Exists(Path.Combine(Root, "raw-reports")), Is.True);
        });
    }

    [Test]
    public void Should_FailTheStartNamingTheRoot_When_ARootIsNotWritable()
    {
        var evidence = Directory.CreateDirectory(Path.Combine(Root, "evidence")).FullName;
        Lock(evidence);
        using var provider = StorageServices.Build(StorageServices.Roots(Root));
        var probe = ProbeOf(provider);

        var failure = Assert.ThrowsAsync<InvalidOperationException>(() => probe.StartAsync(CancellationToken.None));

        Assert.That(failure.Message, Does.Contain(evidence).And.Contain("not writable"));
    }

    [Test]
    public void Should_FailTheStart_When_TheReportsRootCannotBeCreated()
    {
        Lock(Root);
        using var provider = StorageServices.Build(StorageServices.Roots(Root));
        var probe = ProbeOf(provider);

        Assert.ThrowsAsync<InvalidOperationException>(() => probe.StartAsync(CancellationToken.None));
    }

    [Test]
    public async Task Should_StopWithoutWork_When_TheHostStops()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));

        await ProbeOf(provider).StopAsync(CancellationToken.None);

        Assert.That(Directory.Exists(Path.Combine(Root, "evidence")), Is.False, "stopping builds nothing");
    }
}
