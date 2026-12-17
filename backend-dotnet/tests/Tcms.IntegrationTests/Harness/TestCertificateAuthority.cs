using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A certificate authority made once per run, which issues the TLS certificate of every test double — the OIDC issuer,
/// GitHub, the LDAP directory (plan 026 Q2) — for <c>localhost</c>, <c>127.0.0.1</c> and <c>host.docker.internal</c>.
/// </summary>
/// <remarks>
/// <para>The Java tests trusted their doubles with a trust-all manager (<c>TlsTestDirectory.TrustAllSockets</c>) or
/// stepped around the https gate (<c>SsoFlowIntegrationTest.LoopbackDiscovery</c>). Here the .NET host trusts this
/// root and nothing more, so the gates the doubles meet are the production ones (plan 026 D14): outbound HTTP through
/// <see cref="TrustInHttpClients"/>, the directory through <c>Tcms:Auth:Ldap:TrustedCaFile</c> =
/// <see cref="RootPemPath"/>, the deployment's own CA setting.</para>
/// <para>The root's private key never leaves the process; its certificate is written to a temporary file so a
/// host setting can name it.</para>
/// </remarks>
public sealed class TestCertificateAuthority
{
    private static readonly Lazy<TestCertificateAuthority> Run = new(Create);

    private readonly RSA rootKey;

    private TestCertificateAuthority(RSA rootKey, X509Certificate2 root, string rootPemPath)
    {
        this.rootKey = rootKey;
        Root = root;
        RootPemPath = rootPemPath;
    }

    /// <summary>The run's authority, made on first use.</summary>
    public static TestCertificateAuthority ForThisRun => Run.Value;

    /// <summary>The root certificate, without its key.</summary>
    public X509Certificate2 Root { get; }

    /// <summary>The root as a PEM file, for a host setting or a container mount.</summary>
    public string RootPemPath { get; }

    /// <summary>A server certificate for the three names a double is reached by, valid for a day.</summary>
    public ServerCertificate IssueServerCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        names.AddDnsName("host.docker.internal");
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(Root, true, false));

        var now = TimeProvider.System.GetUtcNow();
        using var signer = Root.CopyWithPrivateKey(rootKey);
        using var issued = request.Create(signer, now.AddHours(-1), now.AddDays(1), SerialNumber());
        using var withKey = issued.CopyWithPrivateKey(key);

        // Kestrel on macOS cannot serve from an ephemeral key; a PKCS#12 round trip gives it a persisted one.
        var forServer = X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pkcs12), null);
        return new ServerCertificate(forServer, issued.ExportCertificatePem(), key.ExportPkcs8PrivateKeyPem());
    }

    /// <summary>Whether <paramref name="certificate"/> chains to this root, and to nothing else.</summary>
    public bool Issued(X509Certificate? certificate)
    {
        if (certificate is null)
        {
            return false;
        }

        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(Root);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        using var presented = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        return chain.Build(presented);
    }

    /// <summary>
    /// Every <see cref="IHttpClientFactory"/> client of the host also trusts this root. Only a chain failure is
    /// forgiven, and only for a certificate this root issued: the host name is still checked.
    /// </summary>
    public void TrustInHttpClients(IServiceCollection services) =>
        services.PostConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(builder => Trust(builder.PrimaryHandler)));

    private void Trust(HttpMessageHandler handler)
    {
        switch (handler)
        {
            case SocketsHttpHandler sockets:
                sockets.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, errors) => Accepts(certificate, errors);
                break;
            case HttpClientHandler client:
                client.ServerCertificateCustomValidationCallback = (_, certificate, _, errors) => Accepts(certificate, errors);
                break;
            default:
                throw new InvalidOperationException(
                    $"A primary handler of type {handler.GetType().FullName} cannot be told to trust the test root.");
        }
    }

    private bool Accepts(X509Certificate? certificate, SslPolicyErrors errors) =>
        errors == SslPolicyErrors.None || (errors == SslPolicyErrors.RemoteCertificateChainErrors && Issued(certificate));

    private static TestCertificateAuthority Create()
    {
        var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=TCMS integration tests root", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        var now = TimeProvider.System.GetUtcNow();
        using var selfSigned = request.CreateSelfSigned(now.AddHours(-1), now.AddDays(2));
        var root = X509CertificateLoader.LoadCertificate(selfSigned.RawData);
        var path = Path.Combine(Path.GetTempPath(), $"tcms-test-root-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6))}.pem");
        File.WriteAllText(path, root.ExportCertificatePem());
        return new TestCertificateAuthority(key, root, path);
    }

    private static byte[] SerialNumber()
    {
        var serial = RandomNumberGenerator.GetBytes(16);
        serial[0] &= 0x7F;
        return serial;
    }
}

/// <summary>An issued server certificate: for Kestrel, and as PEM files for a container.</summary>
public sealed record ServerCertificate(X509Certificate2 Certificate, string CertificatePem, string PrivateKeyPem);
