namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class OperatorVerbsTests
{
    private static readonly OperatorVerbs None = new(new Dictionary<string, OperatorVerb>(StringComparer.Ordinal));

    private static readonly string[][] HostArguments =
    [
        [],
        ["--urls", "http://127.0.0.1:0"],
        ["urls=http://127.0.0.1:0"],
        ["Migrate"],
    ];

    [TestCaseSource(nameof(HostArguments))]
    public async Task Should_StartTheWebHost_When_TheFirstArgumentIsNoVerb(string[] args)
    {
        Assert.That(await None.DispatchAsync(args, TextWriter.Null, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Should_ExitTwoNamingTheKnownVerbs_When_TheVerbIsUnknown()
    {
        await using var error = new StringWriter();

        var exitCode = await None.DispatchAsync(["frobnicate"], error, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(2));
            Assert.That(error.ToString(), Does.Contain("Unknown verb 'frobnicate'. Known verbs: none."));
        });
    }

    [Test]
    public async Task Should_ListTheRegisteredVerbs_When_TheVerbIsUnknown()
    {
        var verbs = new OperatorVerbs(new Dictionary<string, OperatorVerb>(StringComparer.Ordinal)
        {
            ["seed"] = (_, _) => Task.FromResult(0),
            ["migrate"] = (_, _) => Task.FromResult(0),
        });
        await using var error = new StringWriter();

        await verbs.DispatchAsync(["frobnicate"], error, CancellationToken.None);

        Assert.That(error.ToString(), Does.Contain("Known verbs: migrate, seed."));
    }

    [Test]
    public async Task Should_RunTheVerbWithTheRemainingArguments_When_TheVerbIsKnown()
    {
        IReadOnlyList<string> received = [];
        var verbs = new OperatorVerbs(new Dictionary<string, OperatorVerb>(StringComparer.Ordinal)
        {
            ["migrate"] = (arguments, _) =>
            {
                received = arguments;
                return Task.FromResult(7);
            },
        });

        var exitCode = await verbs.DispatchAsync(["migrate", "--dry-run"], TextWriter.Null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(7));
            Assert.That(received, Is.EqualTo(new[] { "--dry-run" }));
        });
    }
}
