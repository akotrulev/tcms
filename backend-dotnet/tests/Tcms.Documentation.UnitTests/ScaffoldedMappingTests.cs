using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Documentation.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Documentation.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D29), read back from the model built over the
/// scaffolded documentation tables. Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    private static readonly Type[] Entities =
    [
        typeof(Artifact), typeof(DocBlock), typeof(DocLink), typeof(DocPage), typeof(DocPageVersion), typeof(DocSpace),
    ];

    [TestCaseSource(nameof(Entities))]
    public async Task Should_FilterByCompany_When_TheEntityIsADocumentationTable(Type entity)
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(filters, Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
        });
    }

    [TestCase(typeof(Artifact))]
    [TestCase(typeof(DocPage))]
    public async Task Should_MakeLockVersionTheConcurrencyToken_When_TheJavaMapsVersion(Type entity)
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(Model(scope).FindEntityType(entity)?.FindProperty("LockVersion")?.IsConcurrencyToken, Is.True);
    }

    [TestCase(typeof(DocPage), nameof(DocPage.Path), "ltree")]
    [TestCase(typeof(DocBlock), nameof(DocBlock.Content), "jsonb")]
    [TestCase(typeof(DocPageVersion), nameof(DocPageVersion.Snapshot), "jsonb")]
    public async Task Should_KeepTheStoreType_When_AColumnIsNotPlainText(Type entity, string property, string storeType)
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(Model(scope).FindEntityType(entity)?.FindProperty(property)?.GetColumnType(), Is.EqualTo(storeType));
    }

    [Test]
    public async Task Should_DeclareNoNavigation_When_TheModuleIsMapped()
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var navigations = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(DocumentationServiceCollectionExtensions).Assembly)
            .SelectMany(entity => entity.GetNavigations())
            .Select(navigation => $"{navigation.DeclaringEntityType.Name}.{navigation.Name}");

        Assert.That(navigations, Is.Empty);
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
