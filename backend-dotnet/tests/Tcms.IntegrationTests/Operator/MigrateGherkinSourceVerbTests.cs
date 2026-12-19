using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Operator;

/// <summary>
/// <c>migrate-gherkin-source</c> as an operator runs it (plan 033 Q1): the usage refusals, the refusals about its two
/// arguments, a dry run and a run. The exit codes and sentences are Java <c>MigrateGherkinSourceCommand</c>'s.
/// </summary>
/// <remarks>Non-parallelizable for the reason <c>OperatorVerbTest</c> gives: an in-process verb writes to the process console.</remarks>
[TestFixture]
[Category("BothBackends")]
[NonParallelizable]
public sealed class MigrateGherkinSourceVerbTests : BothBackendsTest
{
    private OperatorVerbRunner? runner;

    private OperatorVerbFlow Verbs => new(runner!);

    private GherkinMigrationProbe Rows => new(Suite.OwnerConnectionString);

    [OneTimeSetUp]
    public void StartTheRunner() => runner = new OperatorVerbRunner(Suite.Postgres);

    [OneTimeTearDown]
    public void DisposeTheRunner() => runner?.Dispose();

    [TestCase(new[] { "--actor=ops@acme.test" }, "Missing required argument --slug")]
    [TestCase(new[] { "--slug=acme" }, "Missing required argument --actor")]
    [TestCase(new[] { "--slug=", "--actor=ops@acme.test" }, "Missing required argument --slug")]
    [TestCase(new[] { "--slug=acme", "--slug=umbra", "--actor=ops@acme.test" }, "--slug was given more than once")]
    [TestCase(new[] { "--slug=acme", "--actor=ops@acme.test", "--dry-run=false" }, "--dry-run takes no value")]
    public async Task Should_ExitTwoWithTheUsage_When_TheArgumentsAreWrong(string[] arguments, string complaint)
    {
        var run = await Verbs.MigrateGherkinSourceAsync(arguments, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(2), run.ToString());
            Assert.That(run.Stdout, Does.Contain(complaint), run.ToString());
            Assert.That(run.Stdout, Does.Contain("migrate-gherkin-source --slug=<slug> --actor=<email> [--dry-run]"), run.ToString());
        });
    }

    [Test]
    public async Task Should_ExitTwoNamingBoth_When_NobodyHoldsTheActorsAddress()
    {
        var world = await new GherkinMigrationSeeder(Seed, Ids).SeedAsync(Cancellation);

        var run = await Verbs.MigrateGherkinSourceAsync(
            [$"--slug={world.AcmeSlug}", "--actor=nobody@mgs-acme.test"], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(2), run.ToString());
            Assert.That(run.Stdout, Does.Contain(
                "No account on this instance has the address 'nobody@mgs-acme.test', so there is nobody to author the "
                + $"migration of '{world.AcmeSlug}'."), run.ToString());
        });
    }

    [Test]
    public async Task Should_ExitTwoNamingBoth_When_TheActorIsNotAMember()
    {
        var world = await new GherkinMigrationSeeder(Seed, Ids).SeedAsync(Cancellation);

        var run = await Verbs.MigrateGherkinSourceAsync(
            [$"--slug={world.AcmeSlug}", $"--actor={world.StrangerEmail}"], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(2), run.ToString());
            Assert.That(run.Stdout, Does.Contain(
                $"'{world.StrangerEmail}' is not an active member of '{world.AcmeSlug}', so it cannot author that company's "
                + "case versions. Nothing was migrated."), run.ToString());
        });
    }

    [Test]
    public async Task Should_ExitOne_When_NoCompanyHasTheSlug()
    {
        var world = await new GherkinMigrationSeeder(Seed, Ids).SeedAsync(Cancellation);

        var run = await Verbs.MigrateGherkinSourceAsync(
            [$"--slug={world.AcmeSlug}-gone", $"--actor={world.ActorEmail}"], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), run.ToString());
            Assert.That(run.Stdout, Does.Contain(
                $"No company on this instance has the slug '{world.AcmeSlug}-gone', so '{world.ActorEmail}' has nothing to "
                + "migrate."), run.ToString());
        });
    }

    [Test]
    public async Task Should_ReportEveryCaseAndWriteNothing_When_TheRunIsADryRun()
    {
        var world = await new GherkinMigrationSeeder(Seed, Ids).SeedAsync(Cancellation);

        var run = await Verbs.MigrateGherkinSourceAsync(
            [$"--slug={world.AcmeSlug}", $"--actor={world.ActorEmail}", "--dry-run"], Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Acme, world.Template, Cancellation);
        var current = await Rows.CurrentVersionNoOfAsync(world.Acme, world.Template, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(3), run.ToString());
            Assert.That(run.Stdout, Does.Contain("(dry run").And.Contain("nothing was written)"), run.ToString());
            Assert.That(run.Stdout, Does.Contain("  MGSL-1 would-migrate (3 steps)"), run.ToString());
            Assert.That(run.Stdout, Does.Contain("  MGSL-2 would-migrate (2 steps); background-skipped"), run.ToString());
            Assert.That(run.Stdout, Does.Contain("  MGSL-3 skipped: Line 2"), run.ToString());
            Assert.That(run.Stdout, Does.Contain("  MGSL-4 skipped: Line 4"), run.ToString());
            Assert.That(run.Stdout, Does.Contain("  MGSL-5 skipped: already has steps"), run.ToString());
            Assert.That(run.Stdout, Does.Contain("  MGSM-1 skipped: the actor cannot see this case's project"), run.ToString());
            Assert.That(run.Stdout, Does.Contain(
                "6 case(s) found on gherkin_source: 2 would-migrate, 1 already had steps, 3 still on the blob."), run.ToString());
            Assert.That(run.Stdout, Does.Contain("INCOMPLETE"), run.ToString());
            Assert.That(steps, Is.Empty, run.ToString());
            Assert.That(current, Is.EqualTo(1), run.ToString());
        });
    }

    [Test]
    public async Task Should_WriteTheStepsAndKeepTheRestListed_When_TheRunIsNotADryRun()
    {
        var world = await new GherkinMigrationSeeder(Seed, Ids).SeedAsync(Cancellation);

        var run = await Verbs.MigrateGherkinSourceAsync(
            [$"--slug={world.AcmeSlug}", $"--actor={world.ActorEmail}"], Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Acme, world.Template, Cancellation);
        var current = await Rows.CurrentVersionNoOfAsync(world.Acme, world.Template, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(3), run.ToString());
            Assert.That(run.Stdout, Does.Contain("  MGSL-1 migrated (3 steps)"), run.ToString());
            Assert.That(run.Stdout, Does.Contain(
                "6 case(s) found on gherkin_source: 2 migrated, 1 already had steps, 3 still on the blob."), run.ToString());
            Assert.That(steps, Is.EqualTo(new[]
            {
                "GIVEN a captured payment of 100 EUR",
                "WHEN I refund it",
                "THEN the ledger shows a credit",
            }), run.ToString());
            Assert.That(current, Is.EqualTo(2), run.ToString());
        });
    }
}
