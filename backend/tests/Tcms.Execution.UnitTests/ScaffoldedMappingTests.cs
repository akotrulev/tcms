using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Execution.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Execution.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, D29; plan 028 D6), read back from the model built over
/// the scaffolded execution tables. Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    private static readonly Type[] Entities =
    [
        typeof(AutomationKeyMapping), typeof(Configuration), typeof(DefectLink), typeof(Evidence), typeof(IngestionJob),
        typeof(PlanScopeItem), typeof(RunSchedule), typeof(StepOutcome), typeof(TestExecution), typeof(TestPlan),
        typeof(TestPlanVersion), typeof(TestRun),
    ];

    [TestCaseSource(nameof(Entities))]
    public async Task Should_FilterByCompany_When_TheEntityIsAnExecutionTable(Type entity)
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.True);
            Assert.That(filters, Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
        });
    }

    [TestCase(typeof(StepOutcome), "step_result")]
    [TestCase(typeof(Configuration), "configuration")]
    [TestCase(typeof(TestPlanVersion), "test_plan_version")]
    public async Task Should_KeepTheJavaName_When_TheTableIsScaffolded(Type entity, string table)
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(Model(scope).FindEntityType(entity)?.GetTableName(), Is.EqualTo(table));
    }

    [TestCase(typeof(TestPlan))]
    [TestCase(typeof(TestExecution))]
    [TestCase(typeof(RunSchedule))]
    public async Task Should_MakeLockVersionTheConcurrencyToken_When_TheJavaMapsVersion(Type entity)
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(LockVersion(scope, entity)?.IsConcurrencyToken, Is.True);
    }

    [TestCase(typeof(TestRun))]
    [TestCase(typeof(StepOutcome))]
    public async Task Should_LeaveLockVersionWithoutAToken_When_TheJavaLeavesVersionOff(Type entity)
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(LockVersion(scope, entity)?.IsConcurrencyToken, Is.False);
    }

    [Test]
    public async Task Should_DeclareNoNavigation_When_TheModuleIsMapped()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var navigations = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(TestRun).Assembly)
            .SelectMany(entity => entity.GetNavigations())
            .Select(navigation => $"{navigation.DeclaringEntityType.Name}.{navigation.Name}");

        Assert.That(navigations, Is.Empty);
    }

    private static IProperty? LockVersion(AsyncServiceScope scope, Type entity) =>
        Model(scope).FindEntityType(entity)?.FindProperty(nameof(TestRun.LockVersion));

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
