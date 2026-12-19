using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Crm.UnitTests;

/// <summary><c>AddTcmsCrm()</c> adds the two <c>crm</c> tables of plan 032 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class CrmRegistrationTests
{
    [Test]
    public async Task Should_MapTheCrmTables_When_TheModuleIsRegistered()
    {
        await using var provider = CrmServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(CrmServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "client", "client_contact" }));
    }
}
