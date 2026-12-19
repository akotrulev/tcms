using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Provisioning.UnitTests;

/// <summary>
/// <c>AddTcmsProvisioning()</c> registers the module's assembly as a model module. It maps no table (plan 026 §3), so
/// the model gains nothing from it.
/// </summary>
[TestFixture]
public sealed class ProvisioningRegistrationTests
{
    private static readonly System.Reflection.Assembly Module = typeof(ProvisioningServiceCollectionExtensions).Assembly;

    [Test]
    public async Task Should_RegisterTheAssemblyAndMapNoTable_When_TheModuleIsRegistered()
    {
        await using var provider = ProvisioningServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var modules = provider.GetServices<TcmsModelModule>().Select(module => module.Assembly);
        var mapped = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == Module);

        Assert.Multiple(() =>
        {
            Assert.That(modules, Does.Contain(Module));
            Assert.That(mapped, Is.Empty);
        });
    }
}
