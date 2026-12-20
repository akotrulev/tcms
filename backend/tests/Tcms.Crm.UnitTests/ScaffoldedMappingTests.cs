using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Crm.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Crm.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D27, D29), read back from the model built over the
/// scaffolded crm tables. A concurrency token stands exactly where the Java entity has <c>@Version</c> (plan 032 §1).
/// Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    [TestCase(typeof(Client), true)]
    [TestCase(typeof(ClientContact), true)]
    public async Task Should_GuardTheRowAsTheJavaDoes_When_TheEntityIsMapped(Type entity, bool versioned)
    {
        await using var provider = CrmServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var mapped = Model(scope).FindEntityType(entity);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(
                mapped?.GetDeclaredQueryFilters().Select(filter => filter.Key),
                Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
            Assert.That(
                mapped?.GetProperties().Where(property => property.IsConcurrencyToken).Select(property => property.Name),
                Is.EqualTo(versioned ? new[] { "LockVersion" } : []));
        });
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
