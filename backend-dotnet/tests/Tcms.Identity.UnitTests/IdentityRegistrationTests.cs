using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Project;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary><c>AddTcmsIdentity()</c> adds the fifteen <c>identity</c> tables of plan 026 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class IdentityRegistrationTests
{
    [Test]
    public async Task Should_MapTheIdentityTables_When_TheModuleIsRegistered()
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(IdentityServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "app_user", "user_identity", "user_social_identity", "company_membership", "company_email_domain",
            "membership_invitation", "identity_provider", "role", "permission", "role_assignment",
            "instance_role_assignment", "team", "team_membership", "api_token", "api_token_lookup",
        }));
    }

    [TestCase(typeof(IPermissionCatalogue), typeof(PermissionCatalogue))]
    [TestCase(typeof(IPermissionEvaluator), typeof(PermissionEvaluator))]
    [TestCase(typeof(IAppUserRepository), typeof(AppUserRepository))]
    [TestCase(typeof(ICompanyMembershipRepository), typeof(CompanyMembershipRepository))]
    [TestCase(typeof(IRoleAssignmentRepository), typeof(RoleAssignmentRepository))]
    [TestCase(typeof(IAdminDirectory), typeof(AdminDirectory))]
    [TestCase(typeof(IProjectAccess), typeof(IdentityProjectAccess))]
    [TestCase(typeof(IPeopleDirectory), typeof(IdentityPeopleDirectory))]
    [TestCase(typeof(ITeamDirectory), typeof(IdentityTeamDirectory))]
    [TestCase(typeof(IProjectMemberDirectory), typeof(IdentityProjectMemberDirectory))]
    [TestCase(typeof(PasswordPolicy), typeof(PasswordPolicy))]
    public async Task Should_ResolveThePort_When_TheModuleIsRegistered(Type service, Type implementation)
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetRequiredService(service), Is.TypeOf(implementation), "plan 026 B2 replaced Q1's stand-in");
    }

    [Test]
    public async Task Should_AnswerOnceForTheScope_When_TheEvaluatorIsResolvedTwice()
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var first = scope.ServiceProvider.GetRequiredService<IPermissionEvaluator>();
        var second = scope.ServiceProvider.GetRequiredService<IPermissionEvaluator>();

        Assert.That(second, Is.SameAs(first), "the memo lives as long as the scope");
    }
}
