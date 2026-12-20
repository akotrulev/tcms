using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Auth.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth.UnitTests;

/// <summary>
/// Both sign-in attempt tables are read before any company is known, so neither is filtered by company (ERD §0.1, plan
/// 026 D10). <c>sso_login_attempt</c> carries a NOT NULL <c>company_id</c> naming the company the attempt is against —
/// a target, not the owner.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    [TestCase(typeof(SsoLoginAttempt), "sso_login_attempt")]
    [TestCase(typeof(SocialLoginAttempt), "social_login_attempt")]
    public async Task Should_NotFilterByCompany_When_TheAttemptPrecedesSignIn(Type entity, string table)
    {
        await using var provider = AuthServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var mapped = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.FindEntityType(entity);

        Assert.Multiple(() =>
        {
            Assert.That(mapped?.GetTableName(), Is.EqualTo(table));
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.False);
            Assert.That(mapped?.GetDeclaredQueryFilters(), Is.Empty);
        });
    }
}
