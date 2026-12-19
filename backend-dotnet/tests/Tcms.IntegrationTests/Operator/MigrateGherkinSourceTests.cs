using Tcms.IntegrationTests.Harness;
using Tcms.Repository.Features;
using Tcms.Server;

namespace Tcms.IntegrationTests.Operator;

/// <summary>
/// The one-time backfill off <c>gherkin_source</c>: Java's <c>MigrateGherkinSourceTest</c>, its four nested groups in one
/// class (plan 033 Q1). DotnetOnly: it drives the resolution and <c>GherkinBackfill</c>; the verb itself is
/// <see cref="MigrateGherkinSourceVerbTests"/>'.
/// </summary>
/// <remarks>
/// Two companies on purpose: a run whose company context opened too late reports a clean nothing, and a run that crossed
/// companies looks the same as a right one with only one.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class MigrateGherkinSourceTests : DotnetOnlyTest
{
    private GherkinMigrationWorld world = null!;
    private GherkinMigrationFlow migration = null!;

    private GherkinMigrationProbe Rows => new(Postgres.OwnerConnectionString);

    private CaseWriteProbe Writes => new(Postgres.OwnerConnectionString);

    [SetUp]
    public async Task SeedTheWorld()
    {
        world = await new GherkinMigrationSeeder(Seed, Ids).SeedAsync(Cancellation);
        migration = new GherkinMigrationFlow(App);
    }

    [Test]
    public async Task Should_WriteStepRowsInOrderWithTheirKeywords_When_AScenarioIsMigrated()
    {
        var report = await migration.RunAsync(world, dryRun: false, Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Acme, world.Template, Cancellation);
        var entry = report.Entries.Single(candidate => candidate.CaseKey == "MGSL-1");
        Assert.Multiple(() =>
        {
            Assert.That(entry.Result, Is.EqualTo(GherkinBackfillReport.Outcome.Migrated));
            Assert.That(entry.Steps, Is.EqualTo(3));
            Assert.That(steps, Is.EqualTo(new[]
            {
                "GIVEN a captured payment of 100 EUR",
                "WHEN I refund it",
                "THEN the ledger shows a credit",
            }));
        });
    }

    [Test]
    public async Task Should_WriteAVersionTheActorAuthored_When_AScenarioIsMigrated()
    {
        await migration.RunAsync(world, dryRun: false, Cancellation);

        var versions = await Writes.VersionsOfAsync(world.Acme, world.Template, Cancellation);
        var current = await Rows.CurrentVersionNoOfAsync(world.Acme, world.Template, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 2 }));
            Assert.That(versions.Select(version => version.CreatedBy), Is.EqualTo(new Guid?[] { world.Actor }),
                "a version nobody authored is a change the history cannot attribute");
            Assert.That(versions.Select(version => version.ChangeComment),
                Is.EqualTo(new[] { "Migrated from gherkin_source by migrate-gherkin-source" }));
            Assert.That(current, Is.EqualTo(2), "the case's counter and the version it points at must agree");
        });
    }

    [Test]
    public async Task Should_SnapshotTheSteps_When_AScenarioIsMigrated()
    {
        await migration.RunAsync(world, dryRun: false, Cancellation);

        var snapshot = (await Writes.VersionsOfAsync(world.Acme, world.Template, Cancellation)).Single().Snapshot;
        Assert.Multiple(() =>
        {
            Assert.That(snapshot.StepCount, Is.EqualTo(3), "a run pins the snapshot: an empty one is an empty checklist");
            Assert.That(snapshot.StepKeyword(0), Is.EqualTo("GIVEN"));
            Assert.That(snapshot.StepKeyword(1), Is.EqualTo("WHEN"));
            Assert.That(snapshot.StepKeyword(2), Is.EqualTo("THEN"));
        });
    }

    [Test]
    public async Task Should_LeaveTheBlobUnchanged_When_AScenarioIsMigrated()
    {
        await migration.RunAsync(world, dryRun: false, Cancellation);

        var source = await Rows.GherkinSourceOfAsync(world.Acme, world.Template, Cancellation);
        Assert.That(source, Is.EqualTo(GherkinMigrationSeeder.TemplateBlob), "the blob is the proof the migration was faithful");
    }

    [Test]
    public async Task Should_ReportTheBackgroundAndMigrateTheScenario_When_TheBlobHasBoth()
    {
        var report = await migration.RunAsync(world, dryRun: false, Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Acme, world.WithBackground, Cancellation);
        var title = await Writes.TitleOfAsync(world.Acme, world.WithBackground, Cancellation);
        var entry = report.Entries.Single(candidate => candidate.CaseKey == "MGSL-2");
        Assert.Multiple(() =>
        {
            Assert.That(entry.Result, Is.EqualTo(GherkinBackfillReport.Outcome.Migrated));
            Assert.That(entry.Note, Does.Contain("background-skipped").And.Contain("2 step(s)"));
            Assert.That(steps, Is.EqualTo(new[] { "WHEN I refund it twice", "THEN the second attempt is refused" }));
            Assert.That(title, Is.EqualTo("Refunding the same payment twice"), "the authored title is not overwritten");
        });
    }

    [Test]
    public async Task Should_LeaveTheCaseAlone_When_ItAlreadyHasSteps()
    {
        var report = await migration.RunAsync(world, dryRun: false, Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Acme, world.AlreadyMigrated, Cancellation);
        var versions = await Writes.VersionsOfAsync(world.Acme, world.AlreadyMigrated, Cancellation);
        var entry = report.Entries.Single(candidate => candidate.CaseKey == "MGSL-5");
        Assert.Multiple(() =>
        {
            Assert.That(entry.Result, Is.EqualTo(GherkinBackfillReport.Outcome.AlreadyMigrated));
            Assert.That(entry.Reason, Is.EqualTo("already has steps"));
            Assert.That(steps, Is.EqualTo(new[] { "GIVEN a step somebody already wrote" }));
            Assert.That(versions, Is.Empty);
        });
    }

    [Test]
    public async Task Should_ReportOnlyTheCasesOnTheBlob_When_ACompanyIsMigrated()
    {
        var report = await migration.RunAsync(world, dryRun: false, Cancellation);

        Assert.That(
            report.Entries.Select(entry => entry.CaseKey),
            Is.EquivalentTo(new[] { "MGSL-1", "MGSL-2", "MGSL-3", "MGSL-4", "MGSL-5", "MGSM-1" }),
            "MGSL-6 was never on the blob, and MGSU-1 is another company's");
    }

    [Test]
    public async Task Should_ListTheOutlineWithItsLine_When_TheBlobIsAScenarioOutline()
    {
        var report = await migration.RunAsync(world, dryRun: false, Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Acme, world.Outline, Cancellation);
        var source = await Rows.GherkinSourceOfAsync(world.Acme, world.Outline, Cancellation);
        var entry = report.Entries.Single(candidate => candidate.CaseKey == "MGSL-3");
        Assert.Multiple(() =>
        {
            Assert.That(entry.Result, Is.EqualTo(GherkinBackfillReport.Outcome.NotMigrated));
            Assert.That(entry.Reason, Does.Contain("Line 2").And.Contain("Scenario Outline"));
            Assert.That(steps, Is.Empty);
            Assert.That(source, Is.EqualTo(GherkinMigrationSeeder.OutlineBlob));
        });
    }

    [Test]
    public async Task Should_ListTheLineAndKeepTheBlob_When_TheTextIsNotGherkin()
    {
        var report = await migration.RunAsync(world, dryRun: false, Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Acme, world.Unparsable, Cancellation);
        var versions = await Writes.VersionsOfAsync(world.Acme, world.Unparsable, Cancellation);
        var source = await Rows.GherkinSourceOfAsync(world.Acme, world.Unparsable, Cancellation);
        var entry = report.Entries.Single(candidate => candidate.CaseKey == "MGSL-4");
        Assert.Multiple(() =>
        {
            Assert.That(entry.Result, Is.EqualTo(GherkinBackfillReport.Outcome.NotMigrated));
            Assert.That(entry.Reason, Does.Contain("Line 4"), "a reason with no line is a reason nobody can act on");
            Assert.That(steps, Is.Empty);
            Assert.That(versions, Is.Empty);
            Assert.That(source, Is.EqualTo(GherkinMigrationSeeder.UnparsableBlob));
        });
    }

    [Test]
    public async Task Should_ListTheCaseAndWriteNothing_When_TheActorCannotSeeItsProject()
    {
        var report = await migration.RunAsync(world, dryRun: false, Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Acme, world.Unseen, Cancellation);
        var entry = report.Entries.Single(candidate => candidate.CaseKey == "MGSM-1");
        Assert.Multiple(() =>
        {
            Assert.That(entry.Result, Is.EqualTo(GherkinBackfillReport.Outcome.NotMigrated));
            Assert.That(entry.Reason, Does.Contain("cannot see"));
            Assert.That(steps, Is.Empty, "a snapshot rendered without the grant would record the case as unclassified");
        });
    }

    [Test]
    public async Task Should_CountWhatIsStillOnTheBlob_When_ARunFinishes()
    {
        var report = await migration.RunAsync(world, dryRun: false, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(report.CountOf(GherkinBackfillReport.Outcome.Migrated), Is.EqualTo(2));
            Assert.That(report.CountOf(GherkinBackfillReport.Outcome.AlreadyMigrated), Is.EqualTo(1));
            Assert.That(report.StillOnTheBlob, Is.EqualTo(3), "the outline, the unparsable one and the unreachable one");
        });
    }

    [Test]
    public async Task Should_WriteNothing_When_TheRunIsADryRun()
    {
        var report = await migration.RunAsync(world, dryRun: true, Cancellation);

        var templateSteps = await Rows.StepLinesOfAsync(world.Acme, world.Template, Cancellation);
        var backgroundSteps = await Rows.StepLinesOfAsync(world.Acme, world.WithBackground, Cancellation);
        var versions = await Writes.VersionsOfAsync(world.Acme, world.Template, Cancellation);
        var current = await Rows.CurrentVersionNoOfAsync(world.Acme, world.Template, Cancellation);
        var entry = report.Entries.Single(candidate => candidate.CaseKey == "MGSL-1");
        Assert.Multiple(() =>
        {
            Assert.That(report.DryRun, Is.True);
            Assert.That(entry.Result, Is.EqualTo(GherkinBackfillReport.Outcome.Migrated));
            Assert.That(templateSteps, Is.Empty);
            Assert.That(backgroundSteps, Is.Empty);
            Assert.That(versions, Is.Empty);
            Assert.That(current, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_ReportWhatTheRealRunThenDoes_When_TheRunIsADryRun()
    {
        var rehearsed = await migration.RunAsync(world, dryRun: true, Cancellation);

        var performed = await migration.RunAsync(world, dryRun: false, Cancellation);

        Assert.That(
            rehearsed.Entries.Select(entry => (entry.CaseKey, entry.Result, entry.Steps)),
            Is.EqualTo(performed.Entries.Select(entry => (entry.CaseKey, entry.Result, entry.Steps))));
    }

    [Test]
    public async Task Should_MigrateNothingAndWriteNoSecondVersion_When_TheRunIsRepeated()
    {
        await migration.RunAsync(world, dryRun: false, Cancellation);

        var second = await migration.RunAsync(world, dryRun: false, Cancellation);

        var versions = await Writes.VersionsOfAsync(world.Acme, world.Template, Cancellation);
        var current = await Rows.CurrentVersionNoOfAsync(world.Acme, world.Template, Cancellation);
        var entry = second.Entries.Single(candidate => candidate.CaseKey == "MGSL-1");
        Assert.Multiple(() =>
        {
            Assert.That(second.CountOf(GherkinBackfillReport.Outcome.Migrated), Is.Zero);
            Assert.That(entry.Result, Is.EqualTo(GherkinBackfillReport.Outcome.AlreadyMigrated));
            Assert.That(versions, Has.Count.EqualTo(1));
            Assert.That(current, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_LeaveTheOtherCompanyUntouched_When_OneCompanyIsMigrated()
    {
        await migration.RunAsync(world, dryRun: false, Cancellation);

        var steps = await Rows.StepLinesOfAsync(world.Umbra, world.Foreign, Cancellation);
        var source = await Rows.GherkinSourceOfAsync(world.Umbra, world.Foreign, Cancellation);
        var versions = await Writes.VersionsOfAsync(world.Umbra, world.Foreign, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.Empty);
            Assert.That(source, Is.EqualTo(GherkinMigrationSeeder.TemplateBlob));
            Assert.That(versions, Is.Empty);
        });
    }

    [Test]
    public async Task Should_RefuseNamingTheAddressAndTheCompany_When_NobodyHoldsTheAddress()
    {
        var resolution = await migration.ResolveAsync(world.AcmeSlug, "nobody@mgs-acme.test", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(resolution, Is.TypeOf<GherkinSourceResolution.NoSuchActor>());
            Assert.That(resolution.Message, Does.Contain("nobody@mgs-acme.test").And.Contain(world.AcmeSlug));
            Assert.That(resolution.ExitCode, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_RefuseNamingTheAddressAndTheCompany_When_TheAccountIsNotAMember()
    {
        var resolution = await migration.ResolveAsync(world.AcmeSlug, world.StrangerEmail, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(resolution, Is.TypeOf<GherkinSourceResolution.NotAMember>());
            Assert.That(resolution.Message, Does.Contain(world.StrangerEmail).And.Contain(world.AcmeSlug));
            Assert.That(resolution.ExitCode, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_RefuseTheActor_When_TheMembershipIsOnlyInvited()
    {
        var resolution = await migration.ResolveAsync(world.AcmeSlug, world.InviteeEmail, Cancellation);

        Assert.That(resolution, Is.TypeOf<GherkinSourceResolution.NotAMember>(), resolution.Message);
    }

    [Test]
    public async Task Should_RefuseWithExitOne_When_NoCompanyHasTheSlug()
    {
        var resolution = await migration.ResolveAsync("mgs-no-such-company", world.ActorEmail, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(resolution, Is.TypeOf<GherkinSourceResolution.NoSuchCompany>());
            Assert.That(resolution.ExitCode, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_ResolveTheCompanyAndTheActor_When_TheActorIsAnActiveMember()
    {
        var resolution = await migration.ResolveAsync(world.AcmeSlug, world.ActorEmail, Cancellation);

        Assert.That(resolution, Is.EqualTo(new GherkinSourceResolution.Ready(world.Acme, world.Actor)));
    }
}
