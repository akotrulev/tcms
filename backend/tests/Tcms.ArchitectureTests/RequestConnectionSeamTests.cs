using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// A request keeps one database connection (<c>RequestConnection</c>) and must give it back before it waits on anything
/// else. Outbound HTTP through the factory, the request body and the response do that by themselves; what does not is a
/// file that opens its own wait or its own DI scope, and each such file says so here: it releases, or it is listed with
/// the reason no request reaches it holding one. It reads source text, so a client of a new library is not seen until
/// its construction is added to <see cref="Waits"/>.
/// </summary>
[TestFixture]
public sealed partial class RequestConnectionSeamTests
{
    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    /// <summary>Files that wait, and why none of them can do it while a request keeps a connection.</summary>
    private static readonly Dictionary<string, string> Exempt = new(StringComparer.Ordinal)
    {
        ["src/Tcms.Auth/ApiTokenAuthenticator.cs"] = "runs during authentication, before the request keeps one",
        ["src/Tcms.Auth/SessionEpochs.cs"] = "runs during authentication, before the request keeps one",
        ["src/Tcms.Auth/SsoLoginAttemptPurgeService.cs"] = "a hosted service",
        ["src/Tcms.Server/Verbs/MigrateGherkinSourceVerb.cs"] = "an operator verb",
        ["src/Tcms.Tenancy/Outbox/OutboxDispatcherService.cs"] = "a hosted service",
    };

    [Test]
    public void Should_ReleaseTheConnection_When_AFileWaitsOnSomethingElse()
    {
        var offenders = Waiting()
            .Where(path => !Exempt.ContainsKey(path) && !GivesItBack(File.ReadAllText(Path.Combine(Root, path))));

        Assert.That(offenders, Is.Empty, "call RequestConnection.ReleaseAsync() before the wait, or list the file with its reason");
    }

    [Test]
    public void Should_ListOnlyFilesThatWait_When_AFileIsExempt() =>
        Assert.That(Exempt.Keys.Except(Waiting()), Is.Empty);

    [TestCase("using var client = new SmtpClient();")]
    [TestCase("var connection = new LdapConnection(options)")]
    [TestCase("addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);")]
    [TestCase("await using var scope = scopes.CreateAsyncScope();")]
    [TestCase("using var scope = provider.CreateScope();")]
    [TestCase("await Task.Delay(Interval, time, stoppingToken);")]
    [TestCase("private readonly SemaphoreSlim gate = new(1, 1);")]
    [TestCase("using var client = new HttpClient(handler);")]
    [TestCase("await client.ConnectAsync(host, port, cancellationToken);")]
    public void Should_SeeAWait_When_TheCodeHasOne(string code) => Assert.That(Waits().IsMatch(code), Is.True);

    private static bool GivesItBack(string text) => Release().IsMatch(text);

    private static IEnumerable<string> Waiting() =>
        Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Where(path => !path.Split('/').Any(segment => segment is "obj" or "bin"))
            .Where(path => Waits().IsMatch(File.ReadAllText(Path.Combine(Root, path))));

    [GeneratedRegex(
        @"new\s+(?:SmtpClient|LdapConnection|HttpClient|TcpClient|Socket|ClientWebSocket)\s*\(|\bDns\.|\b(?:client|connection)\.ConnectAsync\(|\bCreate(?:Async)?Scope\(\)|\bTask\.Delay\(|\bSemaphoreSlim\b")]
    private static partial Regex Waits();

    /// <summary>The release itself, or <c>SmtpRelay.OpenAsync</c>, which makes it for both mail senders.</summary>
    [GeneratedRegex(@"RequestConnection\.Release(?:Async)?\(\)|client\.OpenAsync\(")]
    private static partial Regex Release();
}
