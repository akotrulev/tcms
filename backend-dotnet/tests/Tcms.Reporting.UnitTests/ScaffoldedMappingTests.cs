using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Reporting.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D27, D29), read back from the model built over the
/// scaffolded reporting tables. Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    [TestCase(typeof(ReportArtifact))]
    [TestCase(typeof(ReportDefinition))]
    [TestCase(typeof(ReportJob))]
    public async Task Should_FilterByCompany_When_TheEntityIsAReportingTable(Type entity)
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(filters, Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
        });
    }

    [Test]
    public async Task Should_RelateBothArtifactColumnsWithoutNavigations_When_TheJobIsMapped()
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var toArtifact = Model(scope).FindEntityType(typeof(ReportJob))?.GetForeignKeys()
            .Where(key => key.PrincipalEntityType.ClrType == typeof(ReportArtifact))
            .ToList() ?? [];

        Assert.Multiple(() =>
        {
            Assert.That(
                toArtifact.Select(key => key.Properties.Single().Name),
                Is.EquivalentTo(new[] { nameof(ReportJob.ArtifactId), nameof(ReportJob.ModelArtifactId) }));
            Assert.That(toArtifact.Select(key => key.DependentToPrincipal), Has.All.Null);
            Assert.That(toArtifact.Select(key => key.PrincipalToDependent), Has.All.Null);
        });
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
