using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// V3 moves every <c>work_item</c> into <c>issue</c>. Ports the Java <c>tracker.WorkItemMigrationTest</c> (plan 030 Q1, D7).
/// </summary>
/// <remarks>
/// The Java started a container per test. Here one scratch database of the run's container is migrated to V2, seeded as the superuser
/// (two companies, three projects, the five work item statuses in each), then migrated to V3; the tests read that state.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class WorkItemMigrationTests : DotnetOnlyTest
{
    private const string CompanyA = "a0000000-0000-4000-8000-000000000001";
    private const string CompanyB = "a0000000-0000-4000-8000-000000000002";
    private const string ProjectA1 = "b0000000-0000-4000-8000-000000000001";
    private const string ProjectA2 = "b0000000-0000-4000-8000-000000000002";
    private const string ProjectB1 = "b0000000-0000-4000-8000-000000000003";
    private const string UserA = "c0000000-0000-4000-8000-000000000001";
    private const string UserB = "c0000000-0000-4000-8000-000000000002";

    private ScratchDatabase? database;
    private long workItemsBefore;
    private long linksBefore;
    private Guid annotated;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateTwoCompaniesWorkItemsAcrossV3()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v3_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(2, Cancellation);
        await using (var seed = await SqlSession.SuperuserAsync(Database, Cancellation))
        {
            await seed.ExecuteAsync(
                $"""
                INSERT INTO app_user (id, email, canonical_name, status) VALUES
                    ('{UserA}', 'a@wim.test', 'A Person', 'ACTIVE'), ('{UserB}', 'b@wim.test', 'B Person', 'ACTIVE');
                INSERT INTO company (id, slug, display_name) VALUES ('{CompanyA}', 'wim-a', 'wim-a'), ('{CompanyB}', 'wim-b', 'wim-b');
                INSERT INTO project (id, company_id, key, name) VALUES
                    ('{ProjectA1}', '{CompanyA}', 'WIMA', 'WIMA'), ('{ProjectA2}', '{CompanyA}', 'WIMB', 'WIMB'),
                    ('{ProjectB1}', '{CompanyB}', 'WIMC', 'WIMC');
                SELECT set_config('app.current_company', '{CompanyA}', false);
                SELECT tcms_seed_project_defaults(company_id, id) FROM project WHERE company_id = '{CompanyA}';
                SELECT set_config('app.current_company', '{CompanyB}', false);
                SELECT tcms_seed_project_defaults(company_id, id) FROM project WHERE company_id = '{CompanyB}';
                SELECT set_config('app.current_company', '', false);
                INSERT INTO work_item (id, company_id, project_id, title, description, kind, status, priority, due_date,
                                       assignee_id, created_at, created_by, updated_at, deleted_at)
                SELECT gen_random_uuid(), p.company_id, p.id, s.status || ' in ' || p.key, 'seeded', 'TASK', s.status, 'MEDIUM',
                       DATE '2026-09-01', '{UserA}', TIMESTAMPTZ '2026-01-01 00:00:00Z' + (100 - s.age) * INTERVAL '1 day',
                       '{UserB}', now(), CASE WHEN s.status = 'BLOCKED' AND p.id = '{ProjectA1}' THEN now() END
                  FROM project p
                 CROSS JOIN (VALUES ('DONE', 0), ('BLOCKED', 1), ('IN_REVIEW', 2), ('IN_PROGRESS', 3), ('TODO', 4)) AS s(status, age);
                INSERT INTO work_item_link (company_id, work_item_id, target_type, target_id)
                SELECT company_id, id, 'TEST_CASE', gen_random_uuid() FROM work_item;
                INSERT INTO derived_item_annotation (company_id, user_id, source_type, source_id, note, personal_due_date, flagged)
                SELECT company_id, '{UserA}', 'TASK', id, 'mine', DATE '2026-09-09', true
                  FROM work_item WHERE project_id = '{ProjectA1}' ORDER BY created_at LIMIT 1;
                """,
                Cancellation);
            workItemsBefore = await seed.SingleAsync<long>("SELECT count(*) FROM work_item", Cancellation);
            linksBefore = await seed.SingleAsync<long>("SELECT count(*) FROM work_item_link", Cancellation);
            annotated = await seed.SingleAsync<Guid>("SELECT source_id FROM derived_item_annotation", Cancellation);
        }

        Database.MigrateTo(3, Cancellation);
    }

    [OneTimeTearDown]
    public async Task DropTheDatabase()
    {
        if (database is not null)
        {
            await database.DisposeAsync();
        }
    }

    [Test]
    public async Task Should_TurnEveryWorkItemIntoAnIssueAndEveryLink_When_V3Runs()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var issues = await session.SingleAsync<long>("SELECT count(*) FROM issue", Cancellation);
        var links = await session.SingleAsync<long>("SELECT count(*) FROM issue_link", Cancellation);
        var deleted = await session.SingleAsync<long>("SELECT count(*) FROM issue WHERE deleted_at IS NOT NULL", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(workItemsBefore, Is.EqualTo(15), "the fixture's work items");
            Assert.That(linksBefore, Is.EqualTo(15), "the fixture's links");
            Assert.That(issues, Is.EqualTo(15));
            Assert.That(links, Is.EqualTo(15));
            Assert.That(deleted, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_GiveEveryIssueAKeyAndTheStoryLevelTaskType_When_V3Runs()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var keys = await session.SingleAsync<long>("SELECT count(DISTINCT (company_id, issue_key)) FROM issue", Cancellation);
        var foreignPrefix = await session.SingleAsync<long>(
            "SELECT count(*) FROM issue i JOIN project p ON p.id = i.project_id WHERE i.issue_key NOT LIKE p.key || '-%'", Cancellation);
        var types = await session.StringsAsync(
            "SELECT DISTINCT t.name || '|' || t.level FROM issue i JOIN issue_type t ON t.id = i.type_id", Cancellation);
        var parented = await session.SingleAsync<long>("SELECT count(*) FROM issue WHERE parent_id IS NOT NULL", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(keys, Is.EqualTo(15), "a key on each, none shared inside a company");
            Assert.That(foreignPrefix, Is.Zero);
            Assert.That(types, Is.EqualTo(new[] { "Task|STORY" }));
            Assert.That(parented, Is.Zero);
        });
    }

    [Test]
    public async Task Should_NumberKeysOldestFirstAndMoveTheCounterPastThem_When_V3Runs()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var numbering = await session.StringsAsync(
            """
            SELECT p.key || ':' || string_agg(i.key_seq::text, ',' ORDER BY i.created_at, i.id) || ';' || s.next_value
              FROM issue i
              JOIN project p ON p.id = i.project_id
              JOIN project_key_sequence s ON s.project_id = i.project_id
             GROUP BY p.key, s.next_value
             ORDER BY p.key
            """,
            Cancellation);

        Assert.That(numbering, Is.EqualTo(new[] { "WIMA:1,2,3,4,5;6", "WIMB:1,2,3,4,5;6", "WIMC:1,2,3,4,5;6" }));
    }

    [Test]
    public async Task Should_KeepAPrivateNoteResolving_When_ItsWorkItemBecomesAnIssue()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var resolving = await session.SingleAsync<long>(
            """
            SELECT count(*) FROM derived_item_annotation a JOIN issue i ON i.id = a.source_id
             WHERE a.source_id = @annotated AND a.source_type = 'ISSUE'
            """,
            Cancellation,
            ("annotated", annotated));
        var stillTask = await session.SingleAsync<long>(
            "SELECT count(*) FROM derived_item_annotation WHERE source_type = 'TASK'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(resolving, Is.EqualTo(1));
            Assert.That(stillTask, Is.Zero);
        });
    }

    [Test]
    public async Task Should_MapEveryWorkItemStatus_When_V3Runs()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var mapping = await session.StringsAsync(
            "SELECT DISTINCT split_part(i.title, ' in ', 1) || '|' || s.name FROM issue i JOIN issue_status s ON s.id = i.status_id",
            Cancellation);
        var done = await session.SingleAsync<long>("SELECT count(*) FROM issue WHERE done_at IS NOT NULL", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(mapping, Is.EquivalentTo(new[]
            {
                "TODO|Backlog", "IN_PROGRESS|In Progress", "IN_REVIEW|In Review", "BLOCKED|Blocked", "DONE|Done",
            }));
            Assert.That(done, Is.EqualTo(3));
        });
    }
}
