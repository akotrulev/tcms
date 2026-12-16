using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
}
