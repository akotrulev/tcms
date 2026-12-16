using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class TcmsDbContextTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");

    [Test]
    public async Task Should_FilterACompanyOwnedQueryByTheScopesCompany_When_TheScopeHasOne()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);

        var sql = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<ProbeRow>().ToQueryString();

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("WHERE p.company_id = @ef_filter__CurrentCompanyId"));
            Assert.That(sql, Does.Contain("='0193f000-0000-7000-8000-00000000a001'"));
        });
    }

    [Test]
    public async Task Should_MatchNoCompanyRow_When_TheScopeIsTheInstance()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();

        var sql = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<ProbeRow>().ToQueryString();

        Assert.That(sql, Does.EndWith("WHERE FALSE"));
    }

    [Test]
    public async Task Should_LeaveAnInstanceLevelQueryUnfiltered_When_TheEntityIsNotCompanyOwned()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();

        var sql = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<InstanceProbe>().ToQueryString();

        Assert.That(sql, Does.Not.Contain("WHERE"));
    }

    [Test]
    public async Task Should_NameTheFilter_When_ApplyingItToACompanyOwnedEntity()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var probe = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.FindEntityType(typeof(ProbeRow));

        Assert.That(probe?.GetDeclaredQueryFilters().Select(filter => filter.Key), Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }));
    }

    [Test]
    public async Task Should_DeclareTheSchemasExtensions_When_BuildingTheModel()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var model = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().GetService<IDesignTimeModel>().Model;

        Assert.That(
            model.GetAnnotations().Select(annotation => annotation.Name).Where(name => name.StartsWith("Npgsql:PostgresExtension:", StringComparison.Ordinal)),
            Is.EquivalentTo(new[] { "Npgsql:PostgresExtension:ltree", "Npgsql:PostgresExtension:pg_trgm", "Npgsql:PostgresExtension:citext" }));
    }

    [Test]
    public async Task Should_ShareOneModelAndOneInternalProvider_When_ResolvedInTwoScopes()
    {
        await using var provider = TenancyServices.Build();
        await using var first = provider.CreateAsyncScope();
        await using var second = provider.CreateAsyncScope();
        var one = first.ServiceProvider.GetRequiredService<TcmsDbContext>();
        var two = second.ServiceProvider.GetRequiredService<TcmsDbContext>();

        Assert.Multiple(() =>
        {
            Assert.That(two.Model, Is.SameAs(one.Model));
            Assert.That(two.GetService<IModelSource>(), Is.SameAs(one.GetService<IModelSource>()));
        });
    }

    [Test]
    public async Task Should_BuildEachModuleSetsOwnModel_When_TwoHostsRegisterDifferentModules()
    {
        await using var withProbe = TenancyServices.Build(withProbeModule: true);
        await using var withoutProbe = TenancyServices.Build(withProbeModule: false);
        await using var first = withProbe.CreateAsyncScope();
        await using var second = withoutProbe.CreateAsyncScope();

        var withModel = first.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
        var withoutModel = second.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;

        Assert.Multiple(() =>
        {
            Assert.That(withModel.FindEntityType(typeof(ProbeRow)), Is.Not.Null);
            Assert.That(withoutModel.FindEntityType(typeof(ProbeRow)), Is.Null);
        });
    }
}
