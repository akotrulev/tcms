using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>app_user.email</c> keeps <c>citext</c>'s meaning through the mapping: found without case, stored as typed, and
/// unique without case — two casings of one address are never two accounts, which under SSO is an account-takeover
/// shape. Ported from <c>backend/src/test/java/com/tcms/identity/AppUserEmailCaseTest.java</c>.
/// </summary>
/// <remarks>Drives <see cref="Tcms.Identity.IAppUserRepository"/>, which B2 implements; until then every test is red
/// on its <see cref="NotImplementedException"/>.</remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class AppUserEmailCaseTests : DotnetOnlyTest
{
    private string email = string.Empty;
    private Guid userId;

    private IdentityFlow Flow => new(App);

    [SetUp]
    public async Task SeedAMixedCaseAccount()
    {
        email = $"Mixed.Case.{Ids.NewId():N}@Example.Test";
        userId = await Seed.InvitedAccountAsync(email, "Mixed Case", Cancellation);
    }

    [Test]
    public async Task Should_FindTheAccount_When_TheAddressIsAskedInAnyCase()
    {
        var lower = await Flow.FindUserByEmailAsync(email.ToLowerInvariant(), Cancellation);
        var upper = await Flow.FindUserByEmailAsync(email.ToUpperInvariant(), Cancellation);
        var asTyped = await Flow.FindUserByEmailAsync(email, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(lower?.Id, Is.EqualTo(userId), "lower case");
            Assert.That(upper?.Id, Is.EqualTo(userId), "upper case");
            Assert.That(asTyped?.Id, Is.EqualTo(userId), "as typed");
        });
    }

    [Test]
    public async Task Should_KeepTheTypedCasing_When_TheAccountIsRead()
    {
        var account = await Flow.FindUserByIdAsync(userId, Cancellation);

        Assert.That(account?.Email, Is.EqualTo(email),
            "case-insensitive, not case-folding: lower-casing on write would pass the lookup and lose the user's rendering");
    }

    [Test]
    public async Task Should_RefuseASecondAccount_When_TheAddressDiffersOnlyInCase()
    {
        var refused = Assert.CatchAsync<DbUpdateException>(
            () => Flow.InviteUserAsync(Ids.NewId(), email.ToUpperInvariant(), "Impostor", Cancellation));

        Assert.That((refused?.InnerException as PostgresException)?.ConstraintName, Is.EqualTo("uq_app_user_email"),
            "a second casing of the same address is refused by the unique constraint");
    }
}
