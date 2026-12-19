using Microsoft.Extensions.Options;

namespace Tcms.Integration.UnitTests;

/// <summary>
/// The Java <c>OutboundUrlGuardTest</c>. Addresses are written as literals where the answer is "allowed", so no test depends on
/// public DNS.
/// </summary>
[TestFixture]
public sealed class OutboundUrlGuardTests
{
    private static Task<OutboundUrlGuard.Verdict> CheckAsync(string? url, bool allowPrivateHosts = false) =>
        new OutboundUrlGuard(Options.Create(new OutboundOptions { AllowPrivateHosts = allowPrivateHosts }))
            .CheckAsync(url, CancellationToken.None);

    [TestCase("https://192.0.2.10")]
    [TestCase("https://93.184.216.34/rest/api/3/issue/10042?fields=summary")]
    [TestCase("https://[2606:4700::1111]")]
    [TestCase("HTTPS://192.0.2.10")]
    public async Task Should_Allow_When_TheDestinationIsSomebodyElsesPublicServer(string url) =>
        Assert.That(await CheckAsync(url), Is.EqualTo(OutboundUrlGuard.Verdict.Allowed));

    [TestCase("http://93.184.216.34")]
    [TestCase("ftp://acme.atlassian.net")]
    [TestCase("file:///etc/passwd")]
    [TestCase("javascript:alert(1)")]
    [TestCase("//acme.atlassian.net")]
    [TestCase("acme.atlassian.net")]
    public async Task Should_RefuseTheScheme_When_ItIsNotHttps(string url) =>
        Assert.That(await CheckAsync(url), Is.EqualTo(OutboundUrlGuard.Verdict.NotHttps));

    [TestCase("https://127.0.0.1")]
    [TestCase("https://[::1]")]
    [TestCase("https://10.1.2.3")]
    [TestCase("https://172.16.4.5")]
    [TestCase("https://192.168.0.9")]
    [TestCase("https://169.254.169.254/latest/meta-data")]
    [TestCase("https://[fd00::1]")]
    [TestCase("https://[fe80::1]")]
    [TestCase("https://[::ffff:10.0.0.1]")]
    [TestCase("https://100.64.0.1")]
    [TestCase("https://224.0.0.1")]
    [TestCase("https://0.0.0.0")]
    [TestCase("https://[::]")]
    [TestCase("https://localhost")]
    public async Task Should_RefuseTheDestination_When_ItIsInsideThisNetwork(string url) =>
        Assert.That(await CheckAsync(url), Is.EqualTo(OutboundUrlGuard.Verdict.PrivateDestination));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("not a url at all")]
    [TestCase("https://")]
    [TestCase("https:\\\\acme.atlassian.net")]
    public async Task Should_CallItMalformed_When_ItIsNotAUrlWithAHost(string? url) =>
        Assert.That(await CheckAsync(url), Is.EqualTo(OutboundUrlGuard.Verdict.Malformed));

    [Test]
    public async Task Should_CallItUnresolvable_When_TheNameDoesNotResolve() =>
        Assert.That(await CheckAsync("https://nothing.invalid"), Is.EqualTo(OutboundUrlGuard.Verdict.Unresolvable));

    [TestCase("https://10.1.2.3", OutboundUrlGuard.Verdict.Allowed)]
    [TestCase("https://nothing.invalid", OutboundUrlGuard.Verdict.Allowed)]
    [TestCase("http://10.1.2.3", OutboundUrlGuard.Verdict.NotHttps)]
    [TestCase("not a url", OutboundUrlGuard.Verdict.Malformed)]
    public async Task Should_StillDemandAnHttpsUrl_When_PrivateHostsAreAllowed(string url, object verdict) =>
        Assert.That(await CheckAsync(url, allowPrivateHosts: true), Is.EqualTo(verdict));
}
