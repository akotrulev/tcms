using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16, plan 026 D10), read back from the model built over
/// the scaffolded identity tables. Whether the columns match the database is <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    [TestCase(typeof(AppUser), false)]
    [TestCase(typeof(Role), false)]
    [TestCase(typeof(Permission), false)]
    [TestCase(typeof(InstanceRoleAssignment), false)]
    [TestCase(typeof(UserSocialIdentity), false)]
    [TestCase(typeof(MembershipInvitation), false)]
    [TestCase(typeof(ApiTokenLookup), false)]
    [TestCase(typeof(UserIdentity), true)]
    [TestCase(typeof(CompanyMembership), true)]
    [TestCase(typeof(CompanyEmailDomain), true)]
    [TestCase(typeof(IdentityProvider), true)]
    [TestCase(typeof(RoleAssignment), true)]
    [TestCase(typeof(Team), true)]
    [TestCase(typeof(TeamMembership), true)]
    [TestCase(typeof(ApiToken), true)]
    public async Task Should_FilterByCompany_When_TheTableIsUnderRowLevelSecurity(Type entity, bool companyOwned)
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.EqualTo(companyOwned));
            Assert.That(filters, companyOwned ? Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }) : Is.Empty);
        });
    }

    [TestCase(typeof(CompanyMembership), new[] { "company_id", "user_id" })]
    [TestCase(typeof(TeamMembership), new[] { "team_id", "user_id" })]
    public async Task Should_KeyTheRowOnBothColumns_When_TheTableHasACompositeKey(Type entity, string[] columns)
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var key = Model(scope).FindEntityType(entity)?.FindPrimaryKey()?.Properties.Select(property => property.GetColumnName());

        Assert.That(key, Is.EqualTo(columns));
    }

    [Test]
    public async Task Should_MakeLockVersionTheConcurrencyToken_When_TheTableHasOne()
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var lockVersions = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(AppUser).Assembly)
            .SelectMany(entity => entity.GetProperties().Where(property => property.GetColumnName() == "lock_version"))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(lockVersions, Is.Not.Empty, "fixture precondition: identity tables carry lock_version");
            Assert.That(lockVersions.Where(property => !property.IsConcurrencyToken).Select(property => property.DeclaringType.Name), Is.Empty);
        });
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
