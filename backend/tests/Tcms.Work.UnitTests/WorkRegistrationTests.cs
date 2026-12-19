using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Work.UnitTests;

/// <summary><c>AddTcmsWork()</c> adds the one <c>work</c> table of plan 030 §1 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class WorkRegistrationTests
{
    [Test]
    public async Task Should_MapTheAnnotationTable_When_TheModuleIsRegistered()
    {
        await using var provider = WorkServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(WorkServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EqualTo(new[] { "derived_item_annotation" }));
    }
}
