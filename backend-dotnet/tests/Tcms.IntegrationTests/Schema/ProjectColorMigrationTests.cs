using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// V15 back-fills a colour onto every project that existed before it, in every company — a token from the eight,
/// a function of the key — and its CHECK refuses any other.
/// Ported from <c>backend/src/test/java/com/tcms/schema/ProjectColorMigrationTest.java</c>.
/// </summary>
/// <remarks>
/// The Java started a container per test and migrated with Flyway's <c>target("14")</c>. Here one scratch
/// database of the run's container is migrated to V14 by <see cref="Tcms.Tenancy.Persistence.TcmsMigrator"/> over
/// the scripts up to V14, seeded, then migrated to the latest; the three tests read that state.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ProjectColorMigrationTests : DotnetOnlyTest
{
    private ScratchDatabase? database;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateTwoCompaniesProjectsAcrossV15()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v15_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(14, Cancellation);
        await using (var seed = await SqlSession.SuperuserAsync(Database, Cancellation))
        {
            await seed.ExecuteAsync(
                """
                INSERT INTO company (id, slug, display_name) VALUES (gen_random_uuid(), 'clr-a', 'clr-a'), (gen_random_uuid(), 'clr-b', 'clr-b');
                INSERT INTO project (id, company_id, key, name)
                SELECT gen_random_uuid(), c.id, k.key, k.key
                  FROM company c
                  JOIN (VALUES ('clr-a', 'ALPHA'), ('clr-a', 'BETA'), ('clr-a', 'GAMMA'), ('clr-a', 'DELTA'),
                               ('clr-b', 'ALPHA'), ('clr-b', 'EPSILON'), ('clr-b', 'ZETA')) AS k(slug, key)
                    ON k.slug = c.slug;
                """,
                Cancellation);
        }

        Database.MigrateToLatest(Cancellation);
    }

    [OneTimeTearDown]
    public async Task DropTheDatabase()
    {
        await Database.DisposeAsync();
    }

    [Test]
    public async Task Should_ColourEveryProjectInEveryCompany_When_V15Runs()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var colours = await session.StringsAsync("SELECT color FROM project", Cancellation);
        var companyB = await session.SingleAsync<long>(
            "SELECT count(*) FROM project WHERE company_id = (SELECT id FROM company WHERE slug = 'clr-b') AND color IS NOT NULL",
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(colours, Has.Count.EqualTo(7), "the fixture's seven projects");
            Assert.That(colours, Has.All.Match("^project-[1-8]$"), "every colour is one of the eight tokens");
            Assert.That(companyB, Is.EqualTo(3), "the second company's projects too");
        });
    }

    [Test]
    public async Task Should_GiveTheSameKeyTheSameColour_When_TwoCompaniesShareIt()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var colours = await session.StringsAsync("SELECT DISTINCT color FROM project WHERE key = 'ALPHA'", Cancellation);

        Assert.That(colours, Has.Count.EqualTo(1), "ALPHA exists in both companies and hashes the same in each");
    }

    [Test]
    public async Task Should_RefuseAColour_When_ItIsOutsideTheEight()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var refusal = Assert.CatchAsync<PostgresException>(() => session.ExecuteAsync("UPDATE project SET color = 'project-9'", Cancellation));

        Assert.That(refusal.Message, Does.Contain("ck_project_color"));
    }
}
