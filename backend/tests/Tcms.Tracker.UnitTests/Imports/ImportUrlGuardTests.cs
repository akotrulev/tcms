using Microsoft.Extensions.Options;
using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>Ports the Java <c>ImportUrlGuardTest</c>: the matrix against both settings of <c>AllowPrivateHosts</c>.</summary>
[TestFixture]
public sealed class ImportUrlGuardTests
{
    private static Task<ImportUrlGuard.Verdict> CheckAsync(string? url, bool allowPrivateHosts = false) =>
        new ImportUrlGuard(Options.Create(new ImportSettings { AllowPrivateHosts = allowPrivateHosts }))
            .CheckAsync(url, CancellationToken.None);

    [TestCase("https://203.0.113.7", "Allowed")]
    [TestCase("http://203.0.113.7", "NotHttps")]
    [TestCase("ftp://203.0.113.7", "NotHttps")]
    [TestCase("file:///etc/passwd", "NotHttps")]
    [TestCase("https://localhost", "PrivateDestination")]
    [TestCase("https://127.0.0.1", "PrivateDestination")]
    [TestCase("https://10.0.0.1", "PrivateDestination")]
    [TestCase("https://192.168.1.1", "PrivateDestination")]
    [TestCase("https://172.16.0.1", "PrivateDestination")]
    [TestCase("https://169.254.169.254", "PrivateDestination")]
    [TestCase("https://100.64.0.1", "PrivateDestination")]
    [TestCase("https://[::1]", "PrivateDestination")]
    [TestCase("https://[fd00::1]", "PrivateDestination")]
    [TestCase("https://no-such-host.invalid", "Unresolvable")]
    [TestCase(null, "Malformed")]
    [TestCase("", "Malformed")]
    [TestCase("   ", "Malformed")]
    [TestCase("https://not a url at all", "Malformed")]
    [TestCase("https://", "Malformed")]
    public async Task Should_AnswerTheFirstRuleThatRefuses_When_PrivateHostsAreOff(string? url, string verdict) =>
        Assert.That((await CheckAsync(url)).ToString(), Is.EqualTo(verdict));

    [TestCase("https://192.168.1.1", "Allowed")]
    [TestCase("https://no-such-host.invalid", "Allowed")]
    [TestCase("http://192.168.1.1", "NotHttps")]
    public async Task Should_SkipTheDestinationButNotTheScheme_When_PrivateHostsAreOn(string url, string verdict) =>
        Assert.That((await CheckAsync(url, allowPrivateHosts: true)).ToString(), Is.EqualTo(verdict));

    [TestCase("Malformed", "https://your-company.atlassian.net")]
    [TestCase("NotHttps", "must start with https://")]
    [TestCase("Unresolvable", "No server answers to jira.internal.")]
    [TestCase("PrivateDestination", "Tcms:Tracker:Imports:AllowPrivateHosts")]
    public void Should_NameTheHostAndNeverThePath_When_ARefusalIsWorded(string verdict, string fragment)
    {
        var refusal = ImportUrlRefusedException.ForUrl(
            "https://jira.internal/pasted-secret", Enum.Parse<ImportUrlGuard.Verdict>(verdict));

        Assert.That(refusal.Message, Does.Contain(fragment).And.Not.Contain("pasted-secret"));
    }

    [Test]
    public void Should_RefuseToWordIt_When_NothingWasRefused() =>
        Assert.That(
            () => ImportUrlRefusedException.ForUrl("https://example.com", ImportUrlGuard.Verdict.Allowed),
            Throws.TypeOf<ArgumentOutOfRangeException>());
}
