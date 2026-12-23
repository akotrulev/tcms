using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Work.Persistence;

namespace Tcms.Work.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D29), read back from the model built over the
/// scaffolded <c>work</c> tables. Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    [TestCase(typeof(CardAnnotation))]
    [TestCase(typeof(ProjectDigest))]
    public async Task Should_FilterByCompany_When_TheEntityIsMapped(Type entity)
    {
        await using var provider = WorkServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model
            .FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(filters, Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
        });
    }

    [Test]
    public async Task Should_KeyPerPersonAndSource_When_TheAnnotationIsMapped()
    {
        await using var provider = WorkServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var key = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model
            .FindEntityType(typeof(CardAnnotation))?.FindPrimaryKey()?.Properties.Select(property => property.Name);

        Assert.That(key, Is.EqualTo(new[] { "UserId", "SourceType", "SourceId" }));
    }
}
