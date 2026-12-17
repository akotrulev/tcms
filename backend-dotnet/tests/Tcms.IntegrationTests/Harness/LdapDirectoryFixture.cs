using System.Security.Cryptography;
using System.Text;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A real OpenLDAP directory with TLS, in a container — the Java <c>TlsTestDirectory</c>, which ran UnboundID's
/// in-memory server (.NET has none; plan 026 §5). Image <c>osixia/openldap:1.5.0</c>, pinned by tag (Docker Hub, the
/// tag the image's own README names as the stable one). Suffix <c>dc=acme,dc=test</c>, people under
/// <c>ou=people</c>, and a read-only service account <c>cn=service,dc=acme,dc=test</c> the provider searches as.
/// </summary>
/// <remarks>
/// <para>Its certificate is issued per run by <see cref="TestCertificateAuthority"/> for <c>127.0.0.1</c>, so the .NET host
/// binds over <c>ldaps://</c> and trusts it through <c>Tcms:Auth:Ldap:TrustedCaFile</c> — no trust-all socket factory.</para>
/// <para>The Java stack in compose trusts only its JVM's default store and cannot be handed a per-run root, so for it
/// <see cref="UrlFor"/> is the plain <c>ldap://</c> listener via <c>host.docker.internal</c> (plan 026 D14): the search,
/// the bind, the subject key and every refusal are proven on Java; TLS only on .NET.</para>
/// <para>Each test adds its own people (<see cref="AddPersonAsync"/>) under a fresh <c>uid</c>, so tests share the
/// container and never an entry.</para>
/// </remarks>
public sealed class LdapDirectoryFixture : IAsyncDisposable
{
    public const string Image = "osixia/openldap:1.5.0";
    public const string PeopleBase = "ou=people,dc=acme,dc=test";
    public const string ServiceDn = "cn=service,dc=acme,dc=test";

    private const string AdminDn = "cn=admin,dc=acme,dc=test";
    private const int LdapPort = 389;
    private const int LdapsPort = 636;
    private const string CertificateDirectory = "/container/service/slapd/assets/certs";

    private readonly IContainer container;
    private readonly string adminPassword;

    private LdapDirectoryFixture(IContainer container, string adminPassword, string servicePassword)
    {
        this.container = container;
        this.adminPassword = adminPassword;
        ServicePassword = servicePassword;
    }

    /// <summary>The service account's password, fresh per directory.</summary>
    public string ServicePassword { get; }

    public static async Task<LdapDirectoryFixture> StartAsync(CancellationToken cancellationToken)
    {
        var adminPassword = Secret();
        var servicePassword = Secret();
        var certificate = TestCertificateAuthority.ForThisRun.IssueServerCertificate();
        var ready =
            $"ldapwhoami -x -H ldap://localhost:{LdapPort} -D {ServiceDn} -w {servicePassword} && "
            + $"LDAPTLS_REQCERT=never ldapwhoami -x -H ldaps://localhost:{LdapsPort} -D {ServiceDn} -w {servicePassword}";
        var container = new ContainerBuilder(Image)
            .WithEnvironment("LDAP_ORGANISATION", "Acme")
            .WithEnvironment("LDAP_DOMAIN", "acme.test")
            .WithEnvironment("LDAP_ADMIN_PASSWORD", adminPassword)
            .WithEnvironment("LDAP_READONLY_USER", "true")
            .WithEnvironment("LDAP_READONLY_USER_USERNAME", "service")
            .WithEnvironment("LDAP_READONLY_USER_PASSWORD", servicePassword)
            .WithEnvironment("LDAP_TLS_CRT_FILENAME", "tls.crt")
            .WithEnvironment("LDAP_TLS_KEY_FILENAME", "tls.key")
            .WithEnvironment("LDAP_TLS_CA_CRT_FILENAME", "ca.crt")
            .WithEnvironment("LDAP_TLS_VERIFY_CLIENT", "never")
            .WithResourceMapping(Encoding.ASCII.GetBytes(certificate.CertificatePem), FilePath.Of($"{CertificateDirectory}/tls.crt"))
            .WithResourceMapping(Encoding.ASCII.GetBytes(certificate.PrivateKeyPem), FilePath.Of($"{CertificateDirectory}/tls.key"))
            .WithResourceMapping(
                Encoding.ASCII.GetBytes(TestCertificateAuthority.ForThisRun.Root.ExportCertificatePem()),
                FilePath.Of($"{CertificateDirectory}/ca.crt"))
            .WithPortBinding(LdapPort, true)
            .WithPortBinding(LdapsPort, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("sh", "-c", ready))
            .Build();
        await container.StartAsync(cancellationToken);
        var directory = new LdapDirectoryFixture(container, adminPassword, servicePassword);
        await directory.AddAsync(
            $"""
            dn: {PeopleBase}
            objectClass: organizationalUnit
            ou: people
            """,
            cancellationToken);
        return directory;
    }

    /// <summary>
    /// The URL <paramref name="target"/>'s backend binds to: <c>ldaps://127.0.0.1:…</c> for the in-process .NET host,
    /// <c>ldap://host.docker.internal:…</c> for the Java stack (see the remarks).
    /// </summary>
    public string UrlFor(Target target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.IsDotnet
            ? $"ldaps://127.0.0.1:{container.GetMappedPublicPort(LdapsPort)}"
            : $"ldap://{target.HostSeenByTheBackend}:{container.GetMappedPublicPort(LdapPort)}";
    }

    /// <summary>A person under <see cref="PeopleBase"/> as <c>uid=<paramref name="uid"/></c>, an <c>inetOrgPerson</c>.</summary>
    public Task AddPersonAsync(string uid, string mail, string displayName, string password, CancellationToken cancellationToken) =>
        AddAsync(
            $"""
            dn: uid={uid},{PeopleBase}
            objectClass: inetOrgPerson
            uid: {uid}
            cn: {displayName}
            sn: {displayName}
            mail: {mail}
            userPassword: {password}
            """,
            cancellationToken);

    /// <summary>Replaces <c>uid=<paramref name="uid"/></c>'s <c>mail</c> — a rename at the directory.</summary>
    public Task ChangeMailAsync(string uid, string mail, CancellationToken cancellationToken) =>
        LdapToolAsync(
            "ldapmodify",
            $"""
            dn: uid={uid},{PeopleBase}
            changetype: modify
            replace: mail
            mail: {mail}
            """,
            cancellationToken);

    public ValueTask DisposeAsync() => container.DisposeAsync();

    private Task AddAsync(string ldif, CancellationToken cancellationToken) => LdapToolAsync("ldapadd", ldif, cancellationToken);

    private async Task LdapToolAsync(string tool, string ldif, CancellationToken cancellationToken)
    {
        var command = $"{tool} -x -H ldap://localhost:{LdapPort} -D {AdminDn} -w {adminPassword} <<'LDIF'\n{ldif}\nLDIF";
        var result = await container.ExecAsync(["sh", "-c", command], cancellationToken);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"{tool} exited {result.ExitCode}: {result.Stderr}{result.Stdout}");
        }
    }

    private static string Secret() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
}
