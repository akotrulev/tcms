using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Tcms.Provisioning;
using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>The arguments, the usage and the exit codes. What the verb writes is the integration suite's.</summary>
[TestFixture]
public sealed class SeedDemoDataVerbTests
{
    private const string Refused = "Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_app;Timeout=2";

    [TestCase(new[] { "--force" }, true)]
    [TestCase(new[] { "--ConnectionStrings:App=Host=db" }, false)]
    [TestCase(new[] { "--force", "--environment=Development" }, true)]
    public void Should_ReadTheForceFlag_When_Parsed(string[] arguments, bool force)
    {
        var parsed = SeedDemoDataArguments.Parse(arguments);

        Assert.Multiple(() =>
        {
            Assert.That(parsed.Force, Is.EqualTo(force));
            Assert.That(parsed.Unrecognised, Is.Empty);
        });
    }

    [TestCase("--force", true)]
    [TestCase("--reset=all", true)]
    [TestCase("--ConnectionStrings:Owner=Host=db", false)]
    [TestCase("--environment=Development", false)]
    [TestCase("plain", false)]
    public void Should_KeepOnlyItsOwnOptionsFromTheConfiguration_When_Asked(string argument, bool own) =>
        Assert.That(SeedDemoDataArguments.IsOwn(argument), Is.EqualTo(own));

    [Test]
    public async Task Should_ExitTwoNamingTheOption_When_AFlagIsUnknown()
    {
        await using var output = new StringWriter();

        var exitCode = await SeedDemoDataCommand.RunAsync(
            ["--force", "--reset"], output, TextWriter.Null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(2));
            Assert.That(output.ToString(), Does.StartWith("Unrecognised option(s): reset"));
            Assert.That(output.ToString(), Does.Contain("seed-demo-data [--force]"));
        });
    }

    [Test]
    public async Task Should_ExitTwoNamingTheSetting_When_TheAppConnectionIsMissing()
    {
        await using var error = new StringWriter();

        var exitCode = await SeedDemoDataCommand.RunAsync(
            ["--ConnectionStrings:App="], TextWriter.Null, error, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(2));
            Assert.That(error.ToString(), Does.Contain("ConnectionStrings:App is required"));
        });
    }

    /// <summary>
    /// Through the entry point, where the verb is registered. Development validates the container as it is built, so this also
    /// holds that the verb composes every module the seed needs; the bare <c>--force</c> stands before the connection string,
    /// which it must not swallow.
    /// </summary>
    [Test]
    public async Task Should_ExitOne_When_TheDatabaseRefusesTheConnection()
    {
        var entryPoint = typeof(Program).Assembly.EntryPoint ?? throw new InvalidOperationException("No entry point");
        string[] args =
        [
            SeedDemoDataCommand.Name, "--force", $"--ConnectionStrings:App={Refused}", "--environment=Development",
        ];

        var exitCode = await Task.Run(() => entryPoint.Invoke(null, [args]));

        Assert.That(exitCode, Is.EqualTo(1));
    }

    [TestCase(null, 0)]
    [TestCase("Artifact 'x' was refused: Replayed", 3)]
    public async Task Should_PrintTheReportAndExitByItsCompleteness_When_TheSeedRuns(string? refusal, int expected)
    {
        var content = Substitute.For<IDemoProjectSeeder>();
        content.WhenForAnyArgs(seeder => seeder.SeedAsync(default!, default!, default, default, default!, default!, default))
            .Do(call =>
            {
                if (refusal is not null)
                {
                    call.Arg<DemoSeedReport>().Refusal(DemoElement.Artifact, refusal);
                }
            });
        await using var world = new SeedingWorld(content);
        await using var output = new StringWriter();

        var exitCode = await world.Command().SeedAsync(false, output, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(expected));
            Assert.That(output.ToString(), Does.Contain("Seeded demo data"));
        });
    }

    [Test]
    public async Task Should_ExitOneAndPrintNoReport_When_TheSeedFails()
    {
        await using var world = new SeedingWorld(Substitute.For<IDemoProjectSeeder>());
        world.Provisioning.ProvisionAsync(default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("down"));
        await using var output = new StringWriter();

        var exitCode = await world.Command().SeedAsync(false, output, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>The span carries the exit code, and each refusal is counted by the kind of element it was about.</summary>
    [Test]
    public async Task Should_TraceTheRunAndCountEachRefusal_When_AnElementIsRefused()
    {
        var content = Substitute.For<IDemoProjectSeeder>();
        content.WhenForAnyArgs(seeder => seeder.SeedAsync(default!, default!, default, default, default!, default!, default))
            .Do(call => call.Arg<DemoSeedReport>().Refusal(DemoElement.Run, "Run 'x' was refused: Gated"));
        await using var world = new SeedingWorld(content);
        using var signals = new OperatorSignals();

        await world.Command().SeedAsync(false, TextWriter.Null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(signals.ExitCodes("operator.seed_demo_data"), Is.EqualTo(new object[] { 3 }));
            Assert.That(signals.RefusedElements, Has.Count.EqualTo(5).And.All.EqualTo("run"), "one per project");
        });
    }

    [Test]
    public async Task Should_RethrowTheCancellation_When_TheCallerCancels()
    {
        await using var world = new SeedingWorld(Substitute.For<IDemoProjectSeeder>());
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        world.Provisioning.ProvisionAsync(default!, default)
            .ThrowsAsyncForAnyArgs(new OperationCanceledException(cancelled.Token));

        Assert.ThrowsAsync<OperationCanceledException>(
            () => world.Command().SeedAsync(false, TextWriter.Null, cancelled.Token));
    }

    [TestCase(true, "company created")]
    [TestCase(false, "company already existed")]
    public async Task Should_SayWhetherTheCompanyWasCreated_When_Seeding(bool created, string line)
    {
        await using var world = new SeedingWorld(Substitute.For<IDemoProjectSeeder>(), created);
        var seeder = world.Services.GetRequiredService<DemoDataSeeder>();

        var report = await seeder.SeedAsync(false, CancellationToken.None);

        Assert.That(report.Render(), Does.Contain($"(northwind)\n  {line}\n"));
    }
}
