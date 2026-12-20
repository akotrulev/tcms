using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Repository.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D29; plan 027 D4, D9), read back from the model built
/// over the scaffolded repository tables. Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    private static readonly Type[] Entities =
    [
        typeof(AiProposal), typeof(CaseAutomationTag), typeof(CaseClassification), typeof(CaseCondition),
        typeof(CaseConditionOptout), typeof(CaseDocLink), typeof(CaseFlake), typeof(CaseHealth), typeof(CaseTag),
        typeof(Condition), typeof(Suite), typeof(SuiteCase), typeof(SuiteCondition), typeof(SuiteTagRule),
        typeof(SuiteVersion), typeof(TestCase), typeof(TestCaseDraft), typeof(TestCaseVersion), typeof(TestStep),
    ];

    [TestCaseSource(nameof(Entities))]
    public async Task Should_FilterByCompany_When_TheEntityIsARepositoryTable(Type entity)
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(filters, Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
        });
    }

    [TestCase(typeof(TestCase), "test_case")]
    [TestCase(typeof(TestCaseVersion), "test_case_version")]
    [TestCase(typeof(CaseConditionOptout), "case_condition_optout")]
    [TestCase(typeof(CaseHealth), "case_health")]
    public async Task Should_KeepTheJavaName_When_ItIsTheTablesSingular(Type entity, string table)
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(Model(scope).FindEntityType(entity)?.GetTableName(), Is.EqualTo(table));
    }

    [TestCase(typeof(TestCase))]
    [TestCase(typeof(Condition))]
    public async Task Should_MapSearchVectorComputedAndStored_When_TheTableGeneratesIt(Type entity)
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var vector = Model(scope).FindEntityType(entity)?.FindProperty(nameof(TestCase.SearchVector));

        Assert.Multiple(() =>
        {
            Assert.That(vector?.GetColumnName(), Is.EqualTo("search_vector"));
            Assert.That(vector?.GetComputedColumnSql(), Is.Not.Null.And.Contain("to_tsvector"));
            Assert.That(vector?.GetIsStored(), Is.True);
            Assert.That(vector?.ValueGenerated, Is.EqualTo(ValueGenerated.OnAddOrUpdate));
        });
    }

    [Test]
    public async Task Should_MakeLockVersionTheConcurrencyToken_When_TheTableHasOne()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var lockVersions = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(TestCase).Assembly)
            .SelectMany(entity => entity.GetProperties().Where(property => property.GetColumnName() == "lock_version"))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(
                lockVersions.Select(property => property.DeclaringType.ClrType),
                Is.SupersetOf(new[] { typeof(TestCase), typeof(Suite), typeof(Condition) }));
            Assert.That(lockVersions.Where(property => !property.IsConcurrencyToken).Select(property => property.DeclaringType.Name), Is.Empty);
        });
    }

    [Test]
    public async Task Should_DeclareNoNavigation_When_TheModuleIsMapped()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var navigations = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(TestCase).Assembly)
            .SelectMany(entity => entity.GetNavigations())
            .Select(navigation => $"{navigation.DeclaringEntityType.Name}.{navigation.Name}");

        Assert.That(navigations, Is.Empty);
    }

    [TestCase(typeof(CaseTag), "case_id,tag")]
    [TestCase(typeof(CaseClassification), "case_id,value_id")]
    [TestCase(typeof(CaseConditionOptout), "case_id,suite_condition_id")]
    [TestCase(typeof(SuiteCase), "company_id,suite_id,case_id")]
    [TestCase(typeof(SuiteTagRule), "company_id,suite_id,tag")]
    [TestCase(typeof(TestCaseDraft), "case_id,user_id")]
    public async Task Should_KeyOnTheColumns_When_TheJavaHadACompositeIdClass(Type entity, string columns)
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var key = Model(scope).FindEntityType(entity)?.FindPrimaryKey()?.Properties.Select(property => property.GetColumnName());

        Assert.That(key, Is.EqualTo(columns.Split(',')));
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
