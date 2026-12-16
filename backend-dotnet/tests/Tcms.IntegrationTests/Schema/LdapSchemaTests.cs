using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// <c>identity_provider</c>'s per-kind shape check — an OIDC row needs a client id, an LDAP row needs its search
/// base, filter and id attribute and no client id — and <c>tcms_resolve_providers_for_domain</c> answering the
/// kind to <c>tcms_app</c>.
/// Ported from <c>backend/src/test/java/com/tcms/schema/LdapSchemaTest.java</c>.
/// </summary>
/// <remarks>The Java wrote these rows as the superuser; so does this port — the subject is the check, not RLS.</remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class LdapSchemaTests : DotnetOnlyTest
{
    private Guid company;
    private SqlSession? superuser;

    private SqlSession Superuser => superuser ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedACompany()
    {
        company = await Seed.CompanyAsync(Cancellation);
        superuser = await SqlSession.SuperuserAsync(Connections, Cancellation);
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Superuser.DisposeAsync();
    }

    [Test]
    public void Should_RefuseAnOidcRow_When_ItHasNoClientId()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => Superuser.ExecuteAsync(
            """
            INSERT INTO identity_provider (id, company_id, key, kind, display_name, issuer_uri, client_id)
            VALUES (@id, @company, 'oidc-without-a-client', 'OIDC', 'Broken', 'https://issuer.acme.test', NULL)
            """,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company)));

        Assert.That(refusal.Message, Does.Contain("ck_identity_provider_shape"));
    }

    [Test]
    public void Should_RefuseAnLdapRow_When_ItHasNoSearchBaseFilterOrIdAttribute()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => Superuser.ExecuteAsync(
            """
            INSERT INTO identity_provider (id, company_id, key, kind, display_name, issuer_uri, client_id)
            VALUES (@id, @company, 'ldap-without-a-base', 'LDAP', 'Broken', 'ldaps://dc.acme.test:636', NULL)
            """,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company)));

        Assert.That(refusal.Message, Does.Contain("ck_identity_provider_shape"));
    }

    [Test]
    public void Should_RefuseAnLdapRow_When_ItCarriesAClientId()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => Superuser.ExecuteAsync(
            """
            INSERT INTO identity_provider (id, company_id, key, kind, display_name, issuer_uri, client_id,
                                           user_search_base, user_search_filter, user_id_attribute)
            VALUES (@id, @company, 'ldap-with-a-client', 'LDAP', 'Broken', 'ldaps://dc.acme.test:636', 'tcms',
                    'ou=people,dc=acme,dc=test', '(mail={0})', 'objectGUID')
            """,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company)));

        Assert.That(refusal.Message, Does.Contain("ck_identity_provider_shape"), "the shape check binds both ways");
    }

    [Test]
    public async Task Should_AcceptTheRow_When_ADirectoryIsComplete()
    {
        var provider = Ids.NewId();

        await Superuser.ExecuteAsync(
            """
            INSERT INTO identity_provider (id, company_id, key, kind, display_name, issuer_uri, client_id, start_tls,
                                           user_search_base, user_search_filter, user_id_attribute, email_attribute,
                                           display_name_attribute)
            VALUES (@id, @company, 'acme-directory', 'LDAP', 'Acme Directory', 'ldaps://dc.acme.test:636', NULL, FALSE,
                    'ou=people,dc=acme,dc=test', '(|(userPrincipalName={0})(mail={0}))', 'objectGUID', 'mail', 'displayName')
            """,
            Cancellation,
            ("id", provider),
            ("company", company));
        var kind = await Superuser.SingleAsync<string>("SELECT kind FROM identity_provider WHERE id = @id", Cancellation, ("id", provider));

        Assert.That(kind, Is.EqualTo("LDAP"), $"provider {provider}");
    }

    [Test]
    public async Task Should_AnswerTheKindToTheApp_When_DiscoveryResolvesADomain()
    {
        await using var app = await SqlSession.AppAsync(Connections, Cancellation);

        var columns = await app.ColumnNamesAsync("SELECT * FROM tcms_resolve_providers_for_domain('nobody.test')", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(columns, Has.Count.EqualTo(3), "tcms_app may still execute the function after V57 replaced it");
            Assert.That(columns[2], Is.EqualTo("kind"));
        });
    }
}
