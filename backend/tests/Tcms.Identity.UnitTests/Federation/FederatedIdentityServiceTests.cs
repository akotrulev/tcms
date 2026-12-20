using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Tcms.Http;
using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests.Federation;

/// <summary>
/// Ported from <c>backend/src/test/java/com/tcms/identity/FederatedIdentityServiceTest.java</c>: who a verified
/// assertion signs in as — a linked subject, an existing account by verified address, a provisioned one, or nobody.
/// </summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class FederatedIdentityServiceTests
{
    private const string Subject = "kim-at-acme";
    private const string Email = "kim@acme.test";

    private readonly IFederatedAccounts accounts = Substitute.For<IFederatedAccounts>();
    private readonly IAppUserRepository users = Substitute.For<IAppUserRepository>();
    private readonly ICompanyMembershipRepository memberships = Substitute.For<ICompanyMembershipRepository>();
    private readonly FakeTimeProvider clock = new(Providers.Now);

    private FederatedIdentityService Service() =>
        new(accounts, users, memberships, new UuidV7IdGenerator(clock), clock, NullLogger<FederatedIdentityService>.Instance);

    private static FederatedClaims Claims(string? subject = Subject, string? email = Email, bool verified = true, string? name = "Kim Ng") =>
        new(subject, email, verified, name);

    private AppUser ActiveHolder(bool member = true)
    {
        var user = AppUser.Federate(Guid.Parse("01a281a4-0000-7000-8000-0000000000b1"), Email, "Kim Ng", Providers.Now);
        users.FindByEmailAsync(Email, Arg.Any<CancellationToken>()).Returns(user);
        users.FindByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        memberships.IsActiveMemberAsync(Providers.Company, user.Id, Arg.Any<CancellationToken>()).Returns(member);
        return user;
    }

    private UserIdentity Linked(IdentityProvider provider, AppUser user)
    {
        var identity = UserIdentity.Link(Guid.Parse("01a281a4-0000-7000-8000-0000000000c1"), Providers.Company, user.Id, provider.Id, Subject, Email, Providers.Now);
        accounts.FindLinkedAsync(provider.Id, Subject, Arg.Any<CancellationToken>()).Returns(identity);
        return identity;
    }

    [TestCase(null)]
    [TestCase(" ")]
    public async Task Should_Refuse_When_TheAssertionHasNoSubject(string? subject) =>
        Assert.That(await Service().ResolveAsync(Providers.Issuer(jit: true), Claims(subject), CancellationToken.None), Is.TypeOf<FederatedResolution.Refused>());

    [Test]
    public async Task Should_Refuse_When_ThereAreNoClaims() =>
        Assert.That(await Service().ResolveAsync(Providers.Issuer(jit: true), null, CancellationToken.None), Is.TypeOf<FederatedResolution.Refused>());

    [Test]
    public async Task Should_AdmitTheLinkedAccount_When_TheSubjectIsAlreadyLinked()
    {
        var provider = Providers.Issuer();
        var user = ActiveHolder();
        var identity = Linked(provider, user);
        clock.Advance(TimeSpan.FromHours(1));

        var resolution = await Service().ResolveAsync(provider, Claims(email: "renamed@acme.test", verified: false), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(resolution, Is.EqualTo(new FederatedResolution.Resolved(user.Id, Provisioned: false)), "the linked account, whatever the address now says");
            Assert.That(identity.LastLoginAt, Is.EqualTo(clock.GetUtcNow().UtcDateTime), "the login recorded on the identity");
        });
    }

    [Test]
    public async Task Should_Refuse_When_TheLinkedAccountIsDeactivated()
    {
        var provider = Providers.Issuer();
        var user = ActiveHolder();
        user.Deactivate(Providers.Now);
        Linked(provider, user);

        Assert.That(await Service().ResolveAsync(provider, Claims(), CancellationToken.None), Is.TypeOf<FederatedResolution.Refused>());
    }

    [Test]
    public async Task Should_Refuse_When_TheLinkedAccountLeftTheCompany()
    {
        var provider = Providers.Issuer();
        Linked(provider, ActiveHolder(member: false));

        Assert.That(await Service().ResolveAsync(provider, Claims(), CancellationToken.None), Is.TypeOf<FederatedResolution.Refused>());
    }

    [Test]
    public async Task Should_Refuse_When_TheLinkedAccountNoLongerExists()
    {
        var provider = Providers.Issuer();
        var stranger = AppUser.Federate(Guid.Parse("01a281a4-0000-7000-8000-0000000000b2"), "gone@acme.test", "Gone", Providers.Now);
        Linked(provider, stranger);

        Assert.That(await Service().ResolveAsync(provider, Claims(), CancellationToken.None), Is.TypeOf<FederatedResolution.Refused>());
    }

    [TestCase(null)]
    [TestCase("  ")]
    public async Task Should_Refuse_When_AnUnlinkedSubjectBringsNoAddress(string? email) =>
        Assert.That(await Service().ResolveAsync(Providers.Issuer(jit: true), Claims(email: email), CancellationToken.None), Is.TypeOf<FederatedResolution.Refused>());

    [Test]
    public async Task Should_LinkTheHolder_When_AutoLinkIsOnAndTheAddressIsVerified()
    {
        var provider = Providers.Issuer(autoLink: true);
        var user = ActiveHolder();

        var resolution = await Service().ResolveAsync(provider, Claims(email: " kim@acme.test "), CancellationToken.None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(resolution, Is.EqualTo(new FederatedResolution.Resolved(user.Id, Provisioned: false)), "the holder");
            await accounts.Received(1).LinkAsync(
                Arg.Is<UserIdentity>(identity => identity.UserId == user.Id && identity.Subject == Subject && identity.ProviderId == provider.Id),
                Arg.Any<CancellationToken>());
        });
    }

    [Test]
    public async Task Should_RefuseAndLinkNothing_When_TheAddressIsUnverified()
    {
        var provider = Providers.Issuer(autoLink: true, jit: true);
        ActiveHolder();

        var resolution = await Service().ResolveAsync(provider, Claims(verified: false), CancellationToken.None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(resolution, Is.TypeOf<FederatedResolution.Refused>(), "an unverified address reaches nobody's account");
            await accounts.DidNotReceiveWithAnyArgs().LinkAsync(default!, default);
        });
    }

    [Test]
    public async Task Should_Refuse_When_AutoLinkIsOff() =>
        Assert.That(
            await ResolveAgainstAHolder(Providers.Issuer(autoLink: false, jit: true)),
            Is.TypeOf<FederatedResolution.Refused>());

    [Test]
    public async Task Should_Refuse_When_TheHolderIsNotAMemberOfTheProvidersCompany()
    {
        var provider = Providers.Issuer(autoLink: true);
        ActiveHolder(member: false);

        Assert.That(await Service().ResolveAsync(provider, Claims(), CancellationToken.None), Is.TypeOf<FederatedResolution.Refused>());
    }

    [Test]
    public async Task Should_Refuse_When_TheHolderIsDeactivated()
    {
        var provider = Providers.Issuer(autoLink: true);
        ActiveHolder().Deactivate(Providers.Now);

        Assert.That(await Service().ResolveAsync(provider, Claims(), CancellationToken.None), Is.TypeOf<FederatedResolution.Refused>());
    }

    [Test]
    public async Task Should_ProvisionAnActiveMember_When_NobodyHoldsTheAddressAndJitIsOn()
    {
        var provider = Providers.Issuer(jit: true);
        AppUser? provisioned = null;
        CompanyMembership? membership = null;
        await accounts.ProvisionAsync(
            Arg.Do<AppUser>(user => provisioned = user), Arg.Do<CompanyMembership>(row => membership = row), Arg.Any<UserIdentity>(), Arg.Any<CancellationToken>());

        var resolution = await Service().ResolveAsync(provider, Claims(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(resolution, Is.EqualTo(new FederatedResolution.Resolved(provisioned?.Id ?? Guid.Empty, Provisioned: true)), "provisioned");
            Assert.That(provisioned?.IsActive, Is.True, "an active account");
            Assert.That(provisioned?.CanonicalName, Is.EqualTo("Kim Ng"), "named by the assertion");
            Assert.That(membership?.CompanyId, Is.EqualTo(Providers.Company), "in the provider's company");
        });
    }

    [Test]
    public async Task Should_NameTheAccountByItsAddress_When_TheAssertionCarriesNoName()
    {
        AppUser? provisioned = null;
        await accounts.ProvisionAsync(Arg.Do<AppUser>(user => provisioned = user), Arg.Any<CompanyMembership>(), Arg.Any<UserIdentity>(), Arg.Any<CancellationToken>());

        await Service().ResolveAsync(Providers.Issuer(jit: true), Claims(name: null), CancellationToken.None);

        Assert.That(provisioned?.CanonicalName, Is.EqualTo(Email));
    }

    [Test]
    public async Task Should_RefuseAndProvisionNobody_When_JitIsOff()
    {
        var resolution = await Service().ResolveAsync(Providers.Issuer(jit: false), Claims(), CancellationToken.None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(resolution, Is.TypeOf<FederatedResolution.Refused>());
            await accounts.DidNotReceiveWithAnyArgs().ProvisionAsync(default!, default!, default!, default);
        });
    }

    private Task<FederatedResolution> ResolveAgainstAHolder(IdentityProvider provider)
    {
        ActiveHolder();
        return Service().ResolveAsync(provider, Claims(), CancellationToken.None);
    }
}
