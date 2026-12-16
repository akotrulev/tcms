using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth.UnitTests;

/// <summary><c>AddTcmsAuth()</c> adds the two <c>auth</c> tables of plan 026 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class AuthRegistrationTests
{
    [Test]
    public async Task Should_MapTheAuthTables_When_TheModuleIsRegistered()
    {
        await using var provider = AuthServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(AuthServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "sso_login_attempt", "social_login_attempt" }));
    }
}
