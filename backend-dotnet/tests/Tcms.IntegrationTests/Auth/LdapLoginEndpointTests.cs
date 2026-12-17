using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// <c>POST /auth/ldap/{providerId}/login</c> end to end — the directory is real, and the session is TCMS's own. One
/// endpoint, one refusal, and the directory's subject as the key. Ported from
/// <c>backend/src/test/java/com/tcms/auth/LdapLoginEndpointTest.java</c>, with <c>TlsTestDirectory</c> as
/// <see cref="LdapDirectoryFixture"/>.
/// </summary>
/// <remarks>
/// <para>The provider rows are seeded, as the Java wrote them through the repository: registering through the API forces
/// <c>enabled = false</c>. Each test has its own company, provider (which also keys the bind throttle) and directory
/// entry, so nothing one test does to the directory reaches another.</para>
/// <para>The transport differs by target (plan 026 D14): <c>ldaps://</c> trusted through the run's root on .NET, the plain
/// listener on Java, whose JVM cannot be handed that root. Every assertion is the same on both.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class LdapLoginEndpointTests : BothBackendsTest
{
    private const string DirectoryPassword = "directory-password";

    private LdapDirectoryFixture? directory;
    private Guid company;
    private Guid provider;
    private string uid = string.Empty;
    private string danaEmail = string.Empty;

    private LdapDirectoryFixture Directory => directory ?? throw new InvalidOperationException("StartTheDirectory has not run.");

    [OneTimeSetUp]
    public async Task StartTheDirectory()
    {
        directory = await LdapDirectoryFixture.StartAsync(Cancellation);
    }

    [OneTimeTearDown]
    public async Task StopTheDirectory()
    {
        if (directory is not null)
        {
            await directory.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SeedDanaAndHerDirectory()
    {
        uid = $"dana-{Ids.NewId():N}";
        danaEmail = $"{uid}@acme.test";
        company = await Seed.CompanyAsync(Cancellation);
        var dana = await Seed.AccountAsync(danaEmail, "Dana Director", null, Cancellation);
        await Seed.MembershipAsync(company, dana, "Dana Director", MembershipState.Active, Cancellation);
        await Directory.AddPersonAsync(uid, danaEmail, "Dana Director", DirectoryPassword, Cancellation);
        provider = await Seed.DirectoryProviderAsync(
            company,
            new DirectoryProviderRow
            {
                Url = Directory.UrlFor(Suite.Target),
                SealedBindPassword = ProviderSecretSealer.Seal(Suite.ProviderSecretKey(), Directory.ServicePassword),
            },
            Cancellation);
    }

    [Test]
    public async Task Should_SignInWithATcmsSession_When_AnInvitedPersonGivesTheirDirectoryPassword()
    {
        var session = await Api.Ldap.LoginAsync(
            provider, new DirectoryLoginDto { Email = danaEmail, Password = DirectoryPassword }, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(session.Token, Is.Not.Empty);
            Assert.That(session.User.Email, Is.EqualTo(danaEmail));
        });
    }

    [Test]
    public async Task Should_ResolveTheSameIdentity_When_TheDirectoryRenamesTheAddress()
    {
        var renamed = $"{uid}.director@acme.test";
        await Api.Ldap.LoginAsync(
            provider, new DirectoryLoginDto { Email = danaEmail, Password = DirectoryPassword }, HttpStatusCode.OK, Cancellation);
        await Directory.ChangeMailAsync(uid, renamed, Cancellation);

        var second = await Api.Ldap.LoginRawAsync(provider, new DirectoryLoginDto { Email = renamed, Password = DirectoryPassword }, Cancellation);

        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), second.Content);
        Assert.That(await Federation.UserIdentityCountAsync(company, provider, Cancellation), Is.EqualTo(1),
            "(provider, subject) is the key, so a rename at the directory resolves the same row rather than forking a second identity");
    }

    [Test]
    public async Task Should_AnswerTheSameRefusal_When_ThePasswordIsWrongTheProviderDisabledOrUnknown()
    {
        var wrongPassword = await Api.Ldap.LoginRawAsync(provider, new DirectoryLoginDto { Email = danaEmail, Password = "wrong" }, Cancellation);
        await Seed.DisableProviderAsync(company, provider, Cancellation);
        var disabled = await Api.Ldap.LoginRawAsync(provider, new DirectoryLoginDto { Email = danaEmail, Password = DirectoryPassword }, Cancellation);
        var unknown = await Api.Ldap.LoginRawAsync(Ids.NewId(), new DirectoryLoginDto { Email = danaEmail, Password = DirectoryPassword }, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(wrongPassword.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "a wrong password");
            Assert.That(disabled.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "a disabled provider");
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "an unknown provider");
        });
    }

    [Test]
    public async Task Should_RefuseAndProvisionNobody_When_TheDirectoryKnowsAPersonTcmsDoesNot()
    {
        var stranger = $"stranger-{Ids.NewId():N}";
        var strangerEmail = $"{stranger}@acme.test";
        await Directory.AddPersonAsync(stranger, strangerEmail, "Sam Stranger", DirectoryPassword, Cancellation);

        var response = await Api.Ldap.LoginRawAsync(provider, new DirectoryLoginDto { Email = strangerEmail, Password = DirectoryPassword }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
            "they prove who they are to the directory; the refusal is TCMS's own policy (no JIT)");
        Assert.That(await Federation.AccountExistsAsync(strangerEmail, Cancellation), Is.False, "nobody is provisioned");
    }

    [Test]
    public async Task Should_NameNoCauseInTheBodyOrTheHeaders_When_TheSignInIsRefused()
    {
        var response = await Api.Ldap.LoginRawAsync(provider, new DirectoryLoginDto { Email = danaEmail, Password = "wrong" }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(response.Content, Is.Empty, "the body");
            Assert.That(LimitRefusal.From(response).HeaderNames, Does.Not.Contain("X-Reason"), "the headers");
        });
    }
}
