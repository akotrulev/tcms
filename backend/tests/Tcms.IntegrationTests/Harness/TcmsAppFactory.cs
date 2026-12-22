using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Time.Testing;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The .NET host in process, connected as <c>tcms_app</c> through <c>ConnectionStrings:App</c> — the one
/// key the host validates on start and refuses to boot without (plan 025 D24). The host never migrates and
/// is never handed the owner. Every host trusts the run's <see cref="TestCertificateAuthority"/> (outbound HTTP and the
/// directory) and has GitHub sign-in configured (plan 026 D14). No host has a mail
/// relay unless its fixture adds <see cref="MailFixture.HostSettings"/> (plan 026 D16). <see cref="TimeProvider"/> is the factory's <see cref="FakeTimeProvider"/>, unless
/// <paramref name="productionClock"/> keeps the host's own registration; <paramref name="customize"/> adds a
/// fixture's settings and services after the factory's.
/// </summary>
public sealed class TcmsAppFactory(
    string appConnectionString, Action<IWebHostBuilder>? customize = null, bool productionClock = false)
    : WebApplicationFactory<Program>
{
    /// <summary>The clock the host reads; advance it rather than wait.</summary>
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// The host's session signing key, <c>Tcms:Auth:Jwt:Secret</c> (plan 026 §5, D4): random per factory, so no
    /// key is written into the suite, and known to it, so a test can sign a token that differs in one claim.
    /// </summary>
    public string SessionSigningKey { get; } = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));

    /// <summary>
    /// The host's identity-provider secret key, <c>Tcms:Auth:ProviderSecretKey</c> (plan 026 §5, D4): base64 of 32
    /// random bytes per factory, known to the suite so <see cref="ProviderSecretSealer"/> can seal a seeded provider's
    /// secret.
    /// </summary>
    public string ProviderSecretKey { get; } = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// The host's integration secret key, <c>Tcms:Integration:SecretKey</c> (plan 029 D5): base64 of 32 random bytes per
    /// factory, known to the suite so a fixture can seal a seeded channel's credential in the layout the host reads
    /// (<see cref="ProviderSecretSealer"/>'s, which is the Java <c>SecretCipher</c>'s).
    /// </summary>
    public string IntegrationSecretKey { get; } = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    private readonly Lock storageGate = new();
    private DirectoryInfo? storage;

    /// <summary>
    /// The per-run directory holding this host's three blob roots (<c>Storage:Evidence|Reports|RawReports:Root</c>, plan 027 D8): created when the
    /// host builds, so an upload endpoint finds writable roots on every host the harness makes, and deleted when the factory is disposed.
    /// </summary>
    public string StorageDirectory
    {
        get
        {
            lock (storageGate)
            {
                return (storage ??= Directory.CreateTempSubdirectory("tcms-storage-")).FullName;
            }
        }
    }

    /// <summary>A host on <paramref name="appConnectionString"/> with <paramref name="settings"/> layered on the run's.</summary>
    public static TcmsAppFactory WithSettings(string appConnectionString, IReadOnlyList<(string Key, string Value)> settings) =>
        new(appConnectionString, builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });

    /// <summary>
    /// The SPA origin an invitation link starts with, <c>Tcms:Invitation:BaseUrl</c> (plan 026 D16) — the Java's local
    /// default, so a link reads the same on either backend.
    /// </summary>
    public const string InvitationBaseUrl = "http://localhost:5173";

    /// <summary>
    /// A session for <paramref name="userId"/> in <paramref name="companyId"/> at <paramref name="permissionVersion"/>,
    /// signed as this host signs one and valid for an hour of its clock — for a fixture's own host, which
    /// <see cref="ApiTest.IssuedSessionAsync"/> does not sign for.
    /// </summary>
    public string SessionFor(Guid userId, Guid companyId, int permissionVersion, Guid tokenId)
    {
        var now = Time.GetUtcNow();
        return SessionTokenForger.Sign(
            SessionSigningKey,
            new SessionClaims(SessionTokenForger.Issuer, userId, companyId, permissionVersion, tokenId, now, now.AddHours(1)));
    }

    /// <summary>Starts the host now, so a refused configuration fails the fixture rather than its first test.</summary>
    public void Start() => _ = Services;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // NUnit keeps each test's console output in one result document; with every host logging at Information the whole
        // suite's outgrew a string and the run failed after its last test.
        builder.ConfigureLogging(logging => logging.AddFilter<ConsoleLoggerProvider>(level => level >= LogLevel.Warning));
        builder.UseSetting("ConnectionStrings:App", appConnectionString);
        builder.UseSetting("Tcms:Auth:Jwt:Secret", SessionSigningKey);
        builder.UseSetting("Tcms:Auth:ProviderSecretKey", ProviderSecretKey);
        builder.UseSetting("Tcms:Integration:SecretKey", IntegrationSecretKey);
        builder.UseSetting("Tcms:Auth:Ldap:TrustedCaFile", TestCertificateAuthority.ForThisRun.RootPemPath);
        builder.UseSetting("Tcms:Invitation:BaseUrl", InvitationBaseUrl);
        builder.UseSetting("Storage:Evidence:Root", Path.Combine(StorageDirectory, "evidence"));
        builder.UseSetting("Storage:Reports:Root", Path.Combine(StorageDirectory, "reports"));
        builder.UseSetting("Storage:RawReports:Root", Path.Combine(StorageDirectory, "raw-reports"));
        // Plan 028 D4: no host polls the run schedules; the firing tests drive one fire at a time.
        builder.UseSetting("Tcms:RunSchedule:Enabled", "false");
        // Plan 031 D5: no host refreshes the fact log on a schedule or on results; a test drives the refresh it asserts.
        builder.UseSetting("Tcms:Reporting:Enabled", "false");
        foreach (var (key, value) in SocialSettings.GithubOnly)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(TestCertificateAuthority.ForThisRun.TrustInHttpClients);
        if (!productionClock)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Time);
            });
        }

        customize?.Invoke(builder);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            RemoveStorage();
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        RemoveStorage();
        GC.SuppressFinalize(this);
    }

    private void RemoveStorage()
    {
        lock (storageGate)
        {
            storage?.Delete(true);
            storage = null;
        }
    }
}
