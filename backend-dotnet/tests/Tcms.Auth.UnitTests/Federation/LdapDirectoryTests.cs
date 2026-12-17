using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Tcms.Auth.Ldap;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>
/// The refusals of <c>backend/src/test/java/com/tcms/auth/LdapDirectoryTest.java</c> that need no directory: an empty
/// password and an unreachable server are the same null as a wrong password. The binds are
/// <c>LdapLoginEndpointTests</c>' (plan 026 D32).
/// </summary>
[TestFixture]
public sealed class LdapDirectoryTests
{
    private static LdapDirectory Directory() =>
        new(
            Options.Create(new LdapOptions { ConnectTimeout = TimeSpan.FromSeconds(1), ReadTimeout = TimeSpan.FromSeconds(1) }),
            NullLogger<LdapDirectory>.Instance);

    private static LdapTarget TargetAt(string url) =>
        new(url, false, "cn=service,dc=acme,dc=test", "service-password", "ou=people,dc=acme,dc=test", "(mail={0})", "entryUUID", "mail", "cn");

    /// <summary>A loopback port that was free a moment ago: connecting is refused at once rather than timing out.</summary>
    private static int ClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    [TestCase(null)]
    [TestCase("")]
    public async Task Should_RefuseWithoutContactingTheDirectory_When_ThePasswordIsEmpty(string? password)
    {
        using var directory = Directory();

        Assert.That(await directory.AuthenticateAsync(TargetAt("ldaps://never.invalid"), "kim@acme.test", password, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_TheDirectoryIsUnreachable()
    {
        using var directory = Directory();

        var entry = await directory.AuthenticateAsync(TargetAt($"ldap://127.0.0.1:{ClosedPort()}"), "kim@acme.test", "pw", CancellationToken.None);

        Assert.That(entry, Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_TheUrlIsNotOne()
    {
        using var directory = Directory();

        Assert.That(await directory.AuthenticateAsync(TargetAt("not a url"), "kim@acme.test", "pw", CancellationToken.None), Is.Null);
    }

    [Test]
    public void Should_StopWithTheCaller_When_TheRequestIsCancelled()
    {
        using var directory = Directory();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.ThrowsAsync(
            Is.InstanceOf<OperationCanceledException>(),
            () => directory.AuthenticateAsync(TargetAt($"ldap://127.0.0.1:{ClosedPort()}"), "kim@acme.test", "pw", cancelled.Token));
    }
}
