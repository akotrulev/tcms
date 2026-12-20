using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// V20 deletes every release of every company and gives each project a "Main" stack with its open release 1.0.0, then makes
/// <c>release.stack_id</c> NOT NULL (plan 036 D7, system plan 024 D5).
/// </summary>
[TestFixture]
public sealed class ReleaseRebuildMigrationTests : InProcessTest
{
    private ScratchDatabase? database;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateTwoCompaniesReleasesAcrossV20()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v20_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(18, Cancellation);
        await using (var seed = await SqlSession.SuperuserAsync(Database, Cancellation))
        {
            await seed.ExecuteAsync(
                """
                INSERT INTO company (id, slug, display_name) VALUES (gen_random_uuid(), 'rel-a', 'rel-a'), (gen_random_uuid(), 'rel-b', 'rel-b');
                INSERT INTO project (id, company_id, key, name, color)
                SELECT gen_random_uuid(), c.id, k.key, k.key, 'project-1'
                  FROM company c
                  JOIN (VALUES ('rel-a', 'ALPHA'), ('rel-a', 'BETA'), ('rel-b', 'GAMMA')) AS k(slug, key) ON k.slug = c.slug;
                INSERT INTO release (id, company_id, project_id, version, sort_key, status, released_at)
                SELECT gen_random_uuid(), p.company_id, p.id, '2.4', '00002.00004.00000.1', 'RELEASED', now() FROM project p WHERE p.key = 'ALPHA';
                INSERT INTO release (id, company_id, project_id, version, sort_key, status)
                SELECT gen_random_uuid(), p.company_id, p.id, '2.5', '00002.00005.00000.1', 'PLANNED' FROM project p WHERE p.key = 'GAMMA';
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
    public async Task Should_LeaveOnlyMainsOpenRelease_When_EveryOldReleaseIsDeleted()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var rows = await session.StringsAsync(
            "SELECT p.key || ' ' || r.version || ' ' || r.status FROM release r JOIN project p ON p.id = r.project_id ORDER BY p.key",
            Cancellation);

        Assert.That(rows, Is.EqualTo(new[] { "ALPHA 1.0.0 OPEN", "BETA 1.0.0 OPEN", "GAMMA 1.0.0 OPEN" }));
    }

    [Test]
    public async Task Should_GiveEveryProjectOneMainStack_When_V20Runs()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var stacks = await session.StringsAsync(
            "SELECT p.key || ' ' || s.name || ' ' || s.position FROM stack s JOIN project p ON p.id = s.project_id ORDER BY p.key",
            Cancellation);

        Assert.That(stacks, Is.EqualTo(new[] { "ALPHA Main 0", "BETA Main 0", "GAMMA Main 0" }));
    }

    [Test]
    public async Task Should_RequireAStack_When_AReleaseIsDescribed()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var nullable = await session.StringsAsync(
            "SELECT is_nullable FROM information_schema.columns WHERE table_name = 'release' AND column_name = 'stack_id'",
            Cancellation);

        Assert.That(nullable, Is.EqualTo(new[] { "NO" }));
    }

    [Test]
    public async Task Should_ValidateTheStatusChecks_When_V20Runs()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var unvalidated = await session.StringsAsync(
            "SELECT conname FROM pg_constraint WHERE conrelid = 'release'::regclass AND contype = 'c' AND NOT convalidated",
            Cancellation);

        Assert.That(unvalidated, Is.Empty);
    }
}
