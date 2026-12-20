using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Integration.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Integration.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D29), read back from the model built over the
/// scaffolded integration tables. Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    private static readonly Type[] Entities =
    [
        typeof(NotificationChannel), typeof(NotificationDelivery), typeof(NotificationSubscription), typeof(TrackerBinding), typeof(TrackerIdentity), typeof(TrackerIssueCreation),
    ];

    [TestCaseSource(nameof(Entities))]
    public async Task Should_FilterByCompany_When_TheEntityIsAnIntegrationTable(Type entity)
    {
        await using var provider = IntegrationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(filters, Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
        });
    }

    [TestCase(typeof(NotificationChannel))]
    [TestCase(typeof(TrackerBinding))]
    [TestCase(typeof(TrackerIdentity))]
    public async Task Should_MakeLockVersionTheConcurrencyToken_When_TheJavaMapsVersion(Type entity)
    {
        await using var provider = IntegrationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(Model(scope).FindEntityType(entity)?.FindProperty("LockVersion")?.IsConcurrencyToken, Is.True);
    }

    /// <summary>EF leaves a column to its database default when the value equals the sentinel: a disabled row must not.</summary>
    [TestCase(typeof(TrackerBinding), nameof(TrackerBinding.Enabled))]
    [TestCase(typeof(TrackerIdentity), nameof(TrackerIdentity.Enabled))]
    public async Task Should_WriteFalse_When_TheColumnDefaultsToTrue(Type entity, string property)
    {
        await using var provider = IntegrationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(Model(scope).FindEntityType(entity)?.FindProperty(property)?.Sentinel, Is.EqualTo(true));
    }

    [Test]
    public async Task Should_DeclareNoNavigation_When_TheModuleIsMapped()
    {
        await using var provider = IntegrationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var navigations = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(IntegrationServiceCollectionExtensions).Assembly)
            .SelectMany(entity => entity.GetNavigations())
            .Select(navigation => $"{navigation.DeclaringEntityType.Name}.{navigation.Name}");

        Assert.That(navigations, Is.Empty);
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
