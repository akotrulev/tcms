using Microsoft.Extensions.Logging.Abstractions;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class TcmsMigratorTests
{
    private static readonly string RealScripts = Path.Combine(TestContext.CurrentContext.TestDirectory, "db", "migrations");

    private string scratch = string.Empty;

    [SetUp]
    public void CreateScratchDirectory()
    {
        scratch = Directory.CreateTempSubdirectory("tcms-migrations-").FullName;
    }

    [TearDown]
    public void DeleteScratchDirectory()
    {
        Directory.Delete(scratch, recursive: true);
    }

    [Test]
    public void Should_LoadTheScriptsInVersionOrder_When_ReadingTheCopiedScripts()
    {
        var names = TcmsMigrator.LoadScripts(RealScripts).Select(script => MigrationScriptOrder.VersionOf(script.Name));

        // V26–V34 are held for the plans running beside 050 (its D6); 040 took V25, 050 V35 and 041, landing after it, V36.
        // 042 pre-assigned V27 and its integration (scripts/plan-integrate.sh) moved it past V36, to V37. 043 took V38, 044 V39 (their D14).
        // 048 pre-assigned V33 (its D2); its gate task renumbered it past the head of master, to V40 (its D9).
        // 045 wrote V40 (its D13) and renumbered it to V41 when 048 took V40 (045's D39).
        // 047 pre-assigned V32 and its integration moved it past 045's V41, to V42; 046's findings followed, to V43.
        // 049 pre-assigned V34 (its D2); its integration moved it past 046's V43, to V44.
        // V45 is no plan's: two indexes, found while timing the integration suite (2026-12-23).
        Assert.That(names, Is.EqualTo(Enumerable.Range(1, 25).Concat(Enumerable.Range(35, 11))));
    }

    [Test]
    public void Should_KeepTheScriptTextWhole_When_Loading()
    {
        var first = TcmsMigrator.LoadScripts(RealScripts)[0];

        Assert.That(first.Contents, Is.EqualTo(File.ReadAllText(Path.Combine(RealScripts, "V1__initial_schema.sql"))));
    }

    [Test]
    public void Should_Refuse_When_TwoScriptsShareAVersion()
    {
        File.WriteAllText(Path.Combine(scratch, "V2__one.sql"), "SELECT 1;");
        File.WriteAllText(Path.Combine(scratch, "V2__two.sql"), "SELECT 2;");

        Assert.That(() => TcmsMigrator.LoadScripts(scratch), Throws.InvalidOperationException);
    }

    [Test]
    public void Should_Refuse_When_AScriptIsNotNamedForAVersion()
    {
        File.WriteAllText(Path.Combine(scratch, "V1__one.sql"), "SELECT 1;");
        File.WriteAllText(Path.Combine(scratch, "afterthought.sql"), "SELECT 2;");

        Assert.That(() => TcmsMigrator.LoadScripts(scratch), Throws.TypeOf<FormatException>());
    }

    [Test]
    public void Should_StopBeforeConnecting_When_AlreadyCancelled()
    {
        var migrator = new TcmsMigrator("Host=never.invalid;Database=tcms;Username=tcms_owner", RealScripts, NullLoggerFactory.Instance);

        Assert.That(() => migrator.Run(new CancellationToken(canceled: true)), Throws.InstanceOf<OperationCanceledException>());
    }
}
