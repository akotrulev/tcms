using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Work.UnitTests;

/// <summary><c>AddTcmsWork()</c> adds the <c>work</c> tables of plans 030 §1 and 049 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class WorkRegistrationTests
{
    [Test]
    public async Task Should_MapTheWorkTables_When_TheModuleIsRegistered()
    {
        await using var provider = WorkServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(WorkServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "derived_item_annotation", "project_digest" }));
    }
}
