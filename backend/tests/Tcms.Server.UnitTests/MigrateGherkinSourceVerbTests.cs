using System.Diagnostics;
using Tcms.Provisioning;
using Tcms.Repository.Features;
using Tcms.Server.Verbs;

namespace Tcms.Server.UnitTests;

/// <summary>
/// Java's <c>MigrateGherkinSourceCommandTest</c>: the arguments and the exit codes, with the report's lines and the run that
/// reaches no database. What the verb does against one is the integration suite's.
/// </summary>
[TestFixture]
public sealed class MigrateGherkinSourceVerbTests
{
    private const string Refused = "Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_app;Timeout=2";

    [Test]
    public void Should_ReadBothArgumentsWithTheFlagOff_When_OnlyTheyAreGiven()
    {
        var parsed = MigrateGherkinSourceArguments.Parse(["--slug=acme", "--actor=ops@acme.test"]);

        Assert.That(parsed, Is.EqualTo(new MigrateGherkinSourceArguments("acme", "ops@acme.test", DryRun: false)));
    }

    [Test]
    public void Should_RehearseOnly_When_TheDryRunFlagIsPresent()
    {
        var parsed = MigrateGherkinSourceArguments.Parse(["--slug=acme", "--dry-run", "--actor=ops@acme.test"]);

        Assert.That(parsed.DryRun, Is.True);
    }

    [TestCase(new[] { "--slug=acme", "--actor=ops@acme.test", "--dry-run=false" }, "--dry-run takes no value")]
    [TestCase(new[] { "--slug=acme", "--actor=ops@acme.test", "--dry-run=" }, "--dry-run takes no value")]
    [TestCase(new[] { "--actor=ops@acme.test" }, "Missing required argument --slug")]
    [TestCase(new[] { "--slug=acme" }, "Missing required argument --actor")]
    [TestCase(new[] { "--slug=", "--actor=ops@acme.test" }, "Missing required argument --slug")]
    [TestCase(new[] { "--slug=acme", "--slug=other", "--actor=ops@acme.test" }, "--slug was given more than once")]
    public void Should_RefuseTheArguments_When_TheyAreWrong(string[] arguments, string complaint)
    {
        var refusal = Assert.Throws<OperatorUsageException>(() => MigrateGherkinSourceArguments.Parse(arguments));

        Assert.That(refusal.Message, Is.EqualTo(complaint));
    }

    [TestCase("--slug=acme", true)]
    [TestCase("--actor", true)]
    [TestCase("--dry-run", true)]
    [TestCase("--dry-run=false", true)]
    [TestCase("--slugs=acme", false)]
    [TestCase("--ConnectionStrings:App=Host=db", false)]
    public void Should_KeepOnlyTheVerbsOwnArgumentsFromTheConfiguration_When_Asked(string argument, bool own)
    {
        Assert.That(MigrateGherkinSourceArguments.IsOwn(argument), Is.EqualTo(own));
    }

    [Test]
    public void Should_CostTwoForTheActorAndOneForTheSlug_When_TheResolutionRefuses()
    {
        GherkinSourceResolution[] resolutions =
        [
            new GherkinSourceResolution.NoSuchActor("x"),
            new GherkinSourceResolution.NotAMember("x"),
            new GherkinSourceResolution.NoSuchCompany("x"),
            new GherkinSourceResolution.Ready(Guid.Empty, Guid.Empty),
        ];

        Assert.That(resolutions.Select(resolution => resolution.ExitCode), Is.EqualTo(new[] { 2, 2, 1, 0 }));
    }

    [Test]
    public void Should_ReportEveryCountAndExitZero_When_NothingIsLeftOnTheBlob()
    {
        var report = new GherkinBackfillReport(
            DryRun: false,
            [
                GherkinBackfillReport.Entry.Migrated("AC-1", 3, null),
                GherkinBackfillReport.Entry.AlreadyMigrated("AC-2"),
            ]);

        var (exitCode, lines) = MigrateGherkinSourceVerb.Report("acme", report);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(lines, Is.EqualTo(new[]
            {
                "migrate-gherkin-source — company 'acme'",
                "",
                "  AC-1 migrated (3 steps)",
                "  AC-2 skipped: already has steps",
                "",
                "  2 case(s) found on gherkin_source: 1 migrated, 1 already had steps, 0 still on the blob.",
            }));
        });
    }

    [Test]
    public void Should_SayWhatIsLeftAndExitThree_When_ACaseStaysOnTheBlob()
    {
        var report = new GherkinBackfillReport(
            DryRun: true,
            [
                GherkinBackfillReport.Entry.Migrated("AC-1", 2, "background-skipped"),
                GherkinBackfillReport.Entry.NotMigrated("AC-2", "Line 4: not Gherkin"),
            ]);

        var (exitCode, lines) = MigrateGherkinSourceVerb.Report("acme", report);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(3));
            Assert.That(lines, Is.EqualTo(new[]
            {
                "migrate-gherkin-source — company 'acme' (dry run — nothing was written)",
                "",
                "  AC-1 would-migrate (2 steps); background-skipped",
                "  AC-2 skipped: Line 4: not Gherkin",
                "",
                "  2 case(s) found on gherkin_source: 1 would-migrate, 0 already had steps, 1 still on the blob.",
                "",
                "INCOMPLETE — 1 case(s) still hold their procedure only in gherkin_source. Their text is unchanged and the "
                    + "app still shows it; fix each one above and run this again.",
            }));
        });
    }

    [Test]
    public async Task Should_ExitTwoNamingTheSetting_When_TheAppConnectionIsMissing()
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();

        var exitCode = await MigrateGherkinSourceVerb.RunAsync(
            ["--slug=acme", "--actor=ops@acme.test", "--ConnectionStrings:App="], output, error, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(2));
            Assert.That(error.ToString(), Does.Contain("ConnectionStrings:App is required"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    /// <summary>
    /// Development validates the whole container as it is built, so this also holds that the verb composes every module the
    /// backfill needs. The bare <c>--dry-run</c> stands before the connection string, which it must not swallow.
    /// </summary>
    [Test]
    public async Task Should_ExitOne_When_TheDatabaseRefusesTheConnection()
    {
        await using var output = new StringWriter();

        var exitCode = await MigrateGherkinSourceVerb.RunAsync(
            [
                "--slug=acme", "--actor=ops@acme.test", "--dry-run", $"--ConnectionStrings:App={Refused}",
                "--environment=Development",
            ],
            output,
            TextWriter.Null,
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [Test]
    public async Task Should_PrintTheComplaintAboveTheUsage_When_TheArgumentsAreWrong()
    {
        await using var output = new StringWriter();

        var exitCode = await MigrateGherkinSourceVerb.RunAsync(
            ["--slug=acme", $"--ConnectionStrings:App={Refused}"], output, TextWriter.Null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(2));
            Assert.That(output.ToString(), Does.StartWith(
                $"Missing required argument --actor{Environment.NewLine}{Environment.NewLine}Usage:"));
            Assert.That(output.ToString(), Does.Contain("migrate-gherkin-source --slug=<slug> --actor=<email> [--dry-run]"));
        });
    }

    [Test]
    public async Task Should_EmitTheVerbsSpanWithItsExitCode_When_TheRunEnds()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Operator",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);

        await MigrateGherkinSourceVerb.RunAsync(
            ["--slug=acme", "--actor=ops@acme.test", $"--ConnectionStrings:App={Refused}"],
            TextWriter.Null,
            TextWriter.Null,
            CancellationToken.None);

        var span = spans.Single(candidate => candidate.OperationName == "operator.migrate_gherkin_source");
        Assert.Multiple(() =>
        {
            Assert.That(span.GetTagItem("process.exit.code"), Is.EqualTo(1));
            Assert.That(span.Status, Is.EqualTo(ActivityStatusCode.Error));
        });
    }

    /// <summary>
    /// Through the entry point, where the verb is registered: an unregistered name answers <c>2</c> as an unknown verb, and
    /// this run can only answer <c>1</c>.
    /// </summary>
    [Test]
    public async Task Should_DispatchTheVerb_When_TheEntryPointIsGivenItsName()
    {
        var entryPoint = typeof(Program).Assembly.EntryPoint!;
        string[] args = [MigrateGherkinSourceVerb.Name, "--slug=acme", "--actor=ops@acme.test", $"--ConnectionStrings:App={Refused}"];

        var exitCode = await Task.Run(() => entryPoint.Invoke(null, [args]));

        Assert.That(exitCode, Is.EqualTo(1));
    }
}
