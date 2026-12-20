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

/// <summary>
/// TP-081: V20 over releases that something points at. An issue, a test run and an <c>issue_fact</c> row each name a release that is
/// then deleted: the issue and the run lose the pointer (<c>ON DELETE SET NULL</c>), the run keeps its <c>release_version</c> text, and
/// the fact row, which has no foreign key, has its release columns cleared by the migration itself. V20 landed in B1, so these are green
/// today: they are the guard, not a red test, and the plan's list of acceptance tests that fail for a recorded reason does not include them.
/// </summary>
[TestFixture]
public sealed class ReleaseRebuildOverReferencedReleasesTests : InProcessTest
{
    private ScratchDatabase? database;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateReleasesThatRowsPointAtAcrossV20()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v20_refs_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(18, Cancellation);
        await using (var seed = await SqlSession.SuperuserAsync(Database, Cancellation))
        {
            await seed.ExecuteAsync(
                """
                INSERT INTO company (id, slug, display_name) VALUES (gen_random_uuid(), 'ref-a', 'ref-a');
                INSERT INTO project (id, company_id, key, name, color)
                SELECT gen_random_uuid(), c.id, 'REFS', 'REFS', 'project-1' FROM company c WHERE c.slug = 'ref-a';

                INSERT INTO release (id, company_id, project_id, version, sort_key, status, released_at)
                SELECT gen_random_uuid(), p.company_id, p.id, '2.4', '00002.00004.00000.1', 'RELEASED', now() FROM project p;
                INSERT INTO release (id, company_id, project_id, version, sort_key, status)
                SELECT gen_random_uuid(), p.company_id, p.id, '2.5', '00002.00005.00000.1', 'PLANNED' FROM project p;

                INSERT INTO issue_type (id, company_id, project_id, name, level, counts_toward_completion, icon_code, "position")
                SELECT gen_random_uuid(), p.company_id, p.id, 'Story', 'STORY', true, 'story', 1 FROM project p;
                INSERT INTO issue_status (id, company_id, project_id, name, kind, "position")
                SELECT gen_random_uuid(), p.company_id, p.id, 'Done', 'DONE', 1 FROM project p;
                INSERT INTO configuration (id, company_id, project_id, name, is_default)
                SELECT gen_random_uuid(), p.company_id, p.id, 'Default', true FROM project p;

                INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title, rank, release_id)
                SELECT gen_random_uuid(), p.company_id, p.id, 1, 'REFS-1', t.id, s.id, 'Shipped in 2.4', 1, r.id
                  FROM project p
                  JOIN issue_type t ON t.project_id = p.id
                  JOIN issue_status s ON s.project_id = p.id
                  JOIN release r ON r.project_id = p.id AND r.version = '2.4';

                INSERT INTO test_run (id, company_id, project_id, configuration_id, key, key_seq, name, release_version, release_id)
                SELECT gen_random_uuid(), p.company_id, p.id, c.id, 'TR-1', 1, 'Regression 2.4', '2.4', r.id
                  FROM project p
                  JOIN configuration c ON c.project_id = p.id
                  JOIN release r ON r.project_id = p.id AND r.version = '2.4';

                INSERT INTO issue_fact (issue_id, company_id, project_id, issue_key, title, type_name, type_level, counts_toward_completion,
                                        status_name, status_kind, release_id, created_at, status_entered_at, release_assigned_at)
                SELECT i.id, i.company_id, i.project_id, i.issue_key, i.title, 'Story', 'STORY', true,
                       'Done', 'DONE', i.release_id, now(), now(), now()
                  FROM issue i;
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

    [Test, Category("TP-081")]
    public async Task Should_KeepTheIssueWithNoReleaseNoStackAndNoInclusion_When_ItsReleaseIsDeleted()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var rows = await session.StringsAsync(
            "SELECT issue_key || ' ' || coalesce(release_id::text, 'no-release') || ' ' || coalesce(stack_id::text, 'no-stack') || ' ' || "
            + "coalesce(release_included_at::text, 'not-included') FROM issue",
            Cancellation);

        Assert.That(rows, Is.EqualTo(new[] { "REFS-1 no-release no-stack not-included" }));
    }

    [Test, Category("TP-081")]
    public async Task Should_KeepTheRunsVersionTextAndDropItsReleaseId_When_ItsReleaseIsDeleted()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var rows = await session.StringsAsync(
            "SELECT key || ' ' || release_version || ' ' || coalesce(release_id::text, 'no-release') || ' ' || coalesce(release_stack, 'no-stack') FROM test_run",
            Cancellation);

        Assert.That(rows, Is.EqualTo(new[] { "TR-1 2.4 no-release no-stack" }));
    }

    [Test, Category("TP-081")]
    public async Task Should_ClearTheFactsReleaseColumns_When_ItsReleaseIsDeleted()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var rows = await session.StringsAsync(
            "SELECT issue_key || ' ' || coalesce(release_id::text, 'no-release') || ' ' || coalesce(release_assigned_at::text, 'not-assigned') FROM issue_fact",
            Cancellation);

        Assert.That(rows, Is.EqualTo(new[] { "REFS-1 no-release not-assigned" }));
    }

    [Test, Category("TP-081")]
    public async Task Should_LeaveOnlyMainsOpenRelease_When_TheDeletedReleasesWerePointedAt()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var rows = await session.StringsAsync("SELECT version || ' ' || status FROM release", Cancellation);

        Assert.That(rows, Is.EqualTo(new[] { "1.0.0 OPEN" }));
    }
}
