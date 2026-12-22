using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Project.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Project.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D29), read back from the model built over the
/// scaffolded project tables. Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    private static readonly Type[] Entities =
    [
        typeof(ProjectEntity), typeof(ProjectSettings), typeof(ProjectRepo), typeof(CaseStatus), typeof(ClassificationDimension),
        typeof(ClassificationValue), typeof(Review), typeof(ReviewAssignment), typeof(ReviewComment), typeof(ReviewParticipation),
    ];

    [TestCase(typeof(ProjectRepo), "project_repository")]
    [TestCase(typeof(ProjectSettings), "project_settings")]
    public async Task Should_KeepTheJavaName_When_ItDiffersFromTheTablesSingular(Type entity, string table)
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(Model(scope).FindEntityType(entity)?.GetTableName(), Is.EqualTo(table));
    }

    [TestCaseSource(nameof(Entities))]
    public async Task Should_FilterByCompany_When_TheEntityIsAProjectTable(Type entity)
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(filters, Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
        });
    }

    [Test]
    public async Task Should_InsertNeverSplitAsNull_When_TheColumnHasADefault()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var limit = Model(scope).FindEntityType(typeof(ProjectSettings))?.FindProperty(nameof(ProjectSettings.ReleaseAreaLimit));

        Assert.That(limit?.ValueGenerated, Is.EqualTo(ValueGenerated.Never));
    }

    [Test]
    public void Should_SplitAtNine_When_ASettingsRowIsNew()
    {
        var created = ProjectSettings.Initial(
            new Guid("54a00000-0000-4000-8000-000000000001"), new Guid("54a00000-0000-4000-8000-000000000002"), DateTimeOffset.UnixEpoch);

        Assert.That(created.ReleaseAreaLimit, Is.EqualTo((short)9));
    }

    [Test]
    public async Task Should_MakeLockVersionTheConcurrencyToken_When_TheTableHasOne()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var lockVersions = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(ProjectEntity).Assembly)
            .SelectMany(entity => entity.GetProperties().Where(property => property.GetColumnName() == "lock_version"))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(lockVersions, Is.Not.Empty, "fixture precondition: project tables carry lock_version");
            Assert.That(lockVersions.Where(property => !property.IsConcurrencyToken).Select(property => property.DeclaringType.Name), Is.Empty);
        });
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
