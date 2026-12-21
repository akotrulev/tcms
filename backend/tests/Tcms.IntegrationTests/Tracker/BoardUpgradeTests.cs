using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// V22 converts every existing project to the three-column board's six statuses and two boards, and drops the blocking status
/// (plan 037 B2; AC2 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>; TP-016–TP-024).
/// </summary>
/// <remarks>
/// One scratch database is migrated to V21, seeded as the superuser with the old eleven-status workflow, three boards and one issue
/// per old status (two companies with two projects each, a Manager's own statuses in one, a third company with no project), then
/// migrated to the latest version. The expected rows are literals. Every <c>issue</c>, <c>issue_status</c>, <c>board</c> and
/// <c>issue_fact</c> row is under forced row level security and the migrator holds no <c>BYPASSRLS</c>: a conversion statement outside
/// the per-company loop would leave the old rows in place and report success, and the table below would show it.
/// </remarks>
[TestFixture]
public sealed class BoardUpgradeTests : InProcessTest
{
    private const string CompanyA = "a1000000-0000-4000-8000-000000000001";
    private const string CompanyB = "a1000000-0000-4000-8000-000000000002";
    private const string CompanyC = "a1000000-0000-4000-8000-000000000003";

    private const string KeptStatusIds =
        """
        SELECT p.key || ':' || s.name || '=' || s.id
          FROM issue_status s JOIN project p ON p.id = s.project_id
         WHERE s.name IN ('New', 'Refining', 'In review', 'Done') AND p.key IN ('ALPHA', 'GAMMA')
         ORDER BY 1
        """;

    private ScratchDatabase? database;
    private IReadOnlyList<string> keptBefore = [];
    private IReadOnlyList<string> everyStatusIdBefore = [];
    private IReadOnlyDictionary<string, long> issuesBefore = new Dictionary<string, long>();

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateTwoCompaniesAcrossV22()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v22_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(21, Cancellation);
        await using (var seed = await SqlSession.SuperuserAsync(Database, Cancellation))
        {
            await seed.ExecuteAsync(
                $"""
                INSERT INTO company (id, slug, display_name) VALUES
                    ('{CompanyA}', 'upg-a', 'upg-a'), ('{CompanyB}', 'upg-b', 'upg-b'), ('{CompanyC}', 'upg-c', 'upg-c');
                INSERT INTO project (id, company_id, key, name, color) VALUES
                    (gen_random_uuid(), '{CompanyA}', 'ALPHA', 'ALPHA', 'project-1'),
                    (gen_random_uuid(), '{CompanyA}', 'BETA', 'BETA', 'project-2'),
                    (gen_random_uuid(), '{CompanyB}', 'GAMMA', 'GAMMA', 'project-3'),
                    (gen_random_uuid(), '{CompanyB}', 'DELTA', 'DELTA', 'project-4');
                SELECT set_config('app.current_company', '{CompanyA}', false);
                SELECT tcms_seed_project_defaults(company_id, id) FROM project WHERE company_id = '{CompanyA}';
                SELECT set_config('app.current_company', '{CompanyB}', false);
                SELECT tcms_seed_project_defaults(company_id, id) FROM project WHERE company_id = '{CompanyB}';
                SELECT set_config('app.current_company', '', false);

                -- BETA: the Manager renamed In review and added three statuses of their own, and a workflow save since V21
                -- cleared the blocking flag (plan 037 D15), so the Blocked status is found by its name.
                UPDATE issue_status SET name = 'Peer review' WHERE name = 'In review' AND project_id = (SELECT id FROM project WHERE key = 'BETA');
                UPDATE issue_status SET blocking = false WHERE project_id = (SELECT id FROM project WHERE key = 'BETA');
                INSERT INTO issue_status (id, company_id, project_id, name, kind, "position")
                SELECT gen_random_uuid(), p.company_id, p.id, v.name, v.kind, v.position
                  FROM project p
                  CROSS JOIN (VALUES ('Backlog', 'NOT_STARTED', 11), ('QA hold', 'IN_PROGRESS', 12), ('Won''t do', 'DONE', 13)) AS v(name, kind, position)
                 WHERE p.key = 'BETA';

                INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title, rank, status_entered_at)
                SELECT gen_random_uuid(), p.company_id, p.id, v.n, p.key || '-' || v.n, t.id, s.id, v.status, v.n,
                       TIMESTAMPTZ '2026-12-01 10:00:00Z' + v.n * INTERVAL '1 hour'
                  FROM (VALUES
                        ('ALPHA', 1, 'New'), ('ALPHA', 2, 'Refining'), ('ALPHA', 3, 'Ready to develop'), ('ALPHA', 4, 'In progress'),
                        ('ALPHA', 5, 'In review'), ('ALPHA', 6, 'Ready for test'), ('ALPHA', 7, 'In test'), ('ALPHA', 8, 'Ready to deploy'),
                        ('ALPHA', 9, 'Done'), ('ALPHA', 10, 'Rework'), ('ALPHA', 11, 'Blocked'),
                        ('BETA', 1, 'Backlog'), ('BETA', 2, 'QA hold'), ('BETA', 3, 'Won''t do'), ('BETA', 4, 'Peer review'),
                        ('BETA', 5, 'Blocked'),
                        ('GAMMA', 1, 'Rework'), ('GAMMA', 2, 'Blocked'), ('GAMMA', 3, 'Ready for test')
                       ) AS v(project, n, status)
                  JOIN project p ON p.key = v.project
                  JOIN issue_type t ON t.project_id = p.id AND t.name = 'Story'
                  JOIN issue_status s ON s.project_id = p.id AND s.name = v.status;

                UPDATE issue i SET blocked_from_status_id = s.id
                  FROM issue_status s
                 WHERE s.project_id = i.project_id AND s.name = 'In progress' AND i.title = 'Blocked' AND i.issue_key = 'ALPHA-11';

                -- ALPHA-9 (Done) is already in its stack's open release and keeps it; ALPHA-7 (In test) is in none.
                UPDATE issue i SET stack_id = r.stack_id, release_id = r.id,
                                   release_included_at = TIMESTAMPTZ '2026-11-30 09:00:00Z', done_at = TIMESTAMPTZ '2026-11-30 09:00:00Z'
                  FROM release r
                 WHERE r.project_id = i.project_id AND r.status = 'OPEN' AND i.issue_key = 'ALPHA-9';

                INSERT INTO issue_fact (issue_id, company_id, project_id, issue_key, title, type_name, type_level,
                                        counts_toward_completion, status_name, status_kind, created_at, status_entered_at, done_at)
                SELECT i.id, i.company_id, i.project_id, i.issue_key, i.title, t.name, t.level, t.counts_toward_completion,
                       s.name, s.kind, i.created_at, i.status_entered_at, i.done_at
                  FROM issue i JOIN issue_type t ON t.id = i.type_id JOIN issue_status s ON s.id = i.status_id;
                """,
                Cancellation);

            keptBefore = await seed.StringsAsync(KeptStatusIds, Cancellation);
            everyStatusIdBefore = await seed.StringsAsync("SELECT id::text FROM issue_status", Cancellation);
            issuesBefore = await CountsAsync(seed);
        }

        Database.MigrateToLatest(Cancellation);
    }

    [OneTimeTearDown]
    public async Task DropTheDatabase()
    {
        if (database is not null)
        {
            await database.DisposeAsync();
        }
    }

    [Test, Category("AC2"), Category("TP-016")]
    public async Task Should_LandEveryOldStatusInTheNewOne_When_AProjectHasDefaultStatuses()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var landed = await IssuesOfAsync(session, "ALPHA");

        Assert.That(landed, Is.EqualTo(new[]
        {
            "New -> New",
            "Refining -> Refining",
            "Ready to develop -> To do",
            "In progress -> Working",
            "In review -> In review",
            "Ready for test -> Done",
            "In test -> Done",
            "Ready to deploy -> Done",
            "Done -> Done",
            "Rework -> Working",
            "Blocked -> Working",
        }));
    }

    [Test, Category("AC2"), Category("AC12"), Category("TP-017")]
    public async Task Should_MarkTheBlockedIssueInWorking_When_ItWasInTheBlockingStatus()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var marks = await session.StringsAsync(
            """
            SELECT i.issue_key || '|' || s.name || '|' || (i.blocked_at = i.status_entered_at) || '|' || i.blocked_reason || '|' || coalesce(i.blocked_by::text, 'none')
              FROM issue i JOIN issue_status s ON s.id = i.status_id
             WHERE i.blocked_at IS NOT NULL
             ORDER BY i.issue_key
            """,
            Cancellation);

        Assert.That(marks, Is.EqualTo(new[]
        {
            "ALPHA-11|Working|true|Blocked before the upgrade|none",
            "BETA-5|Working|true|Blocked before the upgrade|none",
            "GAMMA-2|Working|true|Blocked before the upgrade|none",
        }));
    }

    [Test, Category("AC2"), Category("TP-018")]
    public async Task Should_MapAManagersOwnStatusByKind_When_TheNameIsNotOneOfTheSix()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var landed = await IssuesOfAsync(session, "BETA");

        Assert.That(landed, Is.EqualTo(new[]
        {
            "Backlog -> To do",
            "QA hold -> Working",
            "Won't do -> Done",
            "Peer review -> Working",
            "Blocked -> Working",
        }));
    }

    [Test, Category("AC2"), Category("TP-019")]
    public async Task Should_ConvertBothCompaniesAndLoseNoIssue_When_TheUpgradeRuns()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var after = await CountsAsync(session);
        var stranded = await session.SingleAsync<long>(
            """
            SELECT count(*) FROM issue i JOIN issue_status s ON s.id = i.status_id
             WHERE s.name NOT IN ('New', 'Refining', 'To do', 'Working', 'In review', 'Done')
            """,
            Cancellation);
        var statusesPerProject = await session.StringsAsync(
            "SELECT p.key || ':' || count(s.id) FROM project p LEFT JOIN issue_status s ON s.project_id = p.id GROUP BY p.key ORDER BY p.key",
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(issuesBefore, Is.EqualTo(new Dictionary<string, long> { [CompanyA] = 16, [CompanyB] = 3, [CompanyC] = 0 }), "the fixture");
            Assert.That(after, Is.EqualTo(issuesBefore), "the issue count of each company is the same before and after");
            Assert.That(stranded, Is.Zero, "no issue is left in a status that was deleted");
            Assert.That(statusesPerProject, Is.EqualTo(new[] { "ALPHA:6", "BETA:6", "DELTA:6", "GAMMA:6" }));
        });
    }

    [Test, Category("AC1"), Category("AC2"), Category("TP-020")]
    public async Task Should_ReplaceEveryBoardWithTheTwoNewOnes_When_TheUpgradeRuns()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var boards = await session.StringsAsync(
            "SELECT p.key || ':' || b.name || '|' || b.kind || '|' || b.position || '|' || b.swimlane_by FROM board b JOIN project p ON p.id = b.project_id ORDER BY p.key, b.position",
            Cancellation);
        var columns = await session.StringsAsync(
            """
            SELECT b.name || ':' || c.position || '|' || c.name || '|' || string_agg(s.name, ',' ORDER BY s.position) || '|' || d.name
              FROM board b
              JOIN project p ON p.id = b.project_id
              JOIN board_column c ON c.board_id = b.id
              JOIN issue_status d ON d.id = c.default_status_id
              JOIN board_column_status bcs ON bcs.column_id = c.id
              JOIN issue_status s ON s.id = bcs.status_id
             WHERE p.key = 'ALPHA'
             GROUP BY b.name, b.position, c.position, c.name, d.name
             ORDER BY b.position, c.position
            """,
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(boards, Is.EqualTo(new[]
            {
                "ALPHA:Board|BUILDING|0|NONE", "ALPHA:Refinement|REFINEMENT|1|NONE",
                "BETA:Board|BUILDING|0|NONE", "BETA:Refinement|REFINEMENT|1|NONE",
                "DELTA:Board|BUILDING|0|NONE", "DELTA:Refinement|REFINEMENT|1|NONE",
                "GAMMA:Board|BUILDING|0|NONE", "GAMMA:Refinement|REFINEMENT|1|NONE",
            }));
            Assert.That(columns, Is.EqualTo(new[]
            {
                "Board:0|To do|To do|To do",
                "Board:1|Working|Working|Working",
                "Board:2|In review|In review|In review",
                "Board:3|In release|Done|Done",
                "Refinement:0|New|New|New",
                "Refinement:1|Refining|Refining|Refining",
                "Refinement:2|Ready|To do|To do",
            }));
        });
    }

    [Test, Category("AC2"), Category("TP-020")]
    public async Task Should_KeepTheIdsOfNewRefiningInReviewAndDone_When_TheUpgradeRuns()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var keptAfter = await session.StringsAsync(KeptStatusIds, Cancellation);
        var added = await session.StringsAsync(
            "SELECT s.id::text FROM issue_status s WHERE s.name IN ('To do', 'Working')", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(keptBefore, Has.Count.EqualTo(8), "four names in two projects");
            Assert.That(keptAfter, Is.EqualTo(keptBefore));
            Assert.That(added, Has.Count.EqualTo(8), "To do and Working in four projects");
            Assert.That(added.Intersect(everyStatusIdBefore), Is.Empty, "a new row, not a renamed one");
        });
    }

    [Test, Category("AC2"), Category("TP-021")]
    public async Task Should_ReadTheNewStatusInTheFactRows_When_AnIssueWasConverted()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var facts = await session.StringsAsync(
            """
            SELECT f.issue_key || '|' || f.status_name || '|' || f.status_kind || '|' || (f.done_at IS NOT NULL)
              FROM issue_fact f
             WHERE f.issue_key IN ('ALPHA-3', 'ALPHA-4', 'ALPHA-6', 'ALPHA-9', 'ALPHA-11', 'BETA-3')
             ORDER BY f.issue_key
            """,
            Cancellation);
        var disagreeing = await session.SingleAsync<long>(
            "SELECT count(*) FROM issue_fact f JOIN issue i ON i.id = f.issue_id JOIN issue_status s ON s.id = i.status_id WHERE f.status_name <> s.name OR f.status_kind <> s.kind",
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(facts, Is.EqualTo(new[]
            {
                "ALPHA-11|Working|IN_PROGRESS|false",
                "ALPHA-3|To do|NOT_STARTED|false",
                "ALPHA-4|Working|IN_PROGRESS|false",
                "ALPHA-6|Done|DONE|true",
                "ALPHA-9|Done|DONE|true",
                "BETA-3|Done|DONE|true",
            }));
            Assert.That(disagreeing, Is.Zero, "every fact row names its issue's status");
        });
    }

    [Test, Category("AC1"), Category("AC2"), Category("TP-022")]
    public async Task Should_FlagTheTypesAndDropTheBlockingColumns_When_TheUpgradeRuns()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var flagged = await session.StringsAsync(
            "SELECT p.key || ':' || string_agg(t.name, ',' ORDER BY t.name) FROM issue_type t JOIN project p ON p.id = t.project_id WHERE t.needs_refinement GROUP BY p.key ORDER BY p.key",
            Cancellation);
        var moves = await session.StringsAsync(
            "SELECT p.key || ':' || count(*) FROM issue_transition m JOIN project p ON p.id = m.project_id GROUP BY p.key ORDER BY p.key",
            Cancellation);
        var roles = await session.StringsAsync(
            "SELECT s.name || '|' || s.kind || '|' || coalesce(s.role, '-') FROM issue_status s JOIN project p ON p.id = s.project_id WHERE p.key = 'BETA' ORDER BY s.position",
            Cancellation);
        var dropped = await session.StringsAsync(
            """
            SELECT table_name || '.' || column_name FROM information_schema.columns
             WHERE (table_name = 'issue_status' AND column_name = 'blocking') OR (table_name = 'issue' AND column_name = 'blocked_from_status_id')
            """,
            Cancellation);
        var index = await session.StringsAsync("SELECT indexname FROM pg_indexes WHERE indexname = 'uq_issue_status_one_blocking'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(flagged, Is.EqualTo(new[] { "ALPHA:Epic,Story", "BETA:Epic,Story", "DELTA:Epic,Story", "GAMMA:Epic,Story" }));
            Assert.That(moves, Is.EqualTo(new[] { "ALPHA:30", "BETA:30", "DELTA:30", "GAMMA:30" }));
            Assert.That(roles, Is.EqualTo(new[]
            {
                "New|NOT_STARTED|-", "Refining|NOT_STARTED|-", "To do|NOT_STARTED|TO_DO",
                "Working|IN_PROGRESS|WORKING", "In review|IN_PROGRESS|IN_REVIEW", "Done|DONE|DONE",
            }));
            Assert.That(dropped, Is.Empty);
            Assert.That(index, Is.Empty);
        });
    }

    [Test, Category("AC2"), Category("AC6"), Category("TP-023")]
    public async Task Should_JoinNoReleaseAndKeepAnExistingOne_When_AnIssueIsMovedToDone()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var inclusion = await session.StringsAsync(
            """
            SELECT i.issue_key || '|' || (i.release_included_at IS NOT NULL) || '|' || coalesce(to_char(i.done_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI'), 'none')
              FROM issue i
             WHERE i.issue_key IN ('ALPHA-6', 'ALPHA-7', 'ALPHA-8', 'ALPHA-9')
             ORDER BY i.issue_key
            """,
            Cancellation);

        Assert.That(inclusion, Is.EqualTo(new[]
        {
            "ALPHA-6|false|2026-12-01 16:00",
            "ALPHA-7|false|2026-12-01 17:00",
            "ALPHA-8|false|2026-12-01 18:00",
            "ALPHA-9|true|2026-11-30 09:00",
        }));
    }

    [Test, Category("AC2"), Category("TP-024")]
    public async Task Should_GiveAProjectWithNoIssuesTheSixStatusesAndTwoBoards_When_AnotherCompanyHasNoProjectAtAll()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var empty = await session.StringsAsync(
            "SELECT string_agg(s.name, ',' ORDER BY s.position) FROM issue_status s JOIN project p ON p.id = s.project_id WHERE p.key = 'DELTA'",
            Cancellation);
        var boards = await session.SingleAsync<long>(
            "SELECT count(*) FROM board b JOIN project p ON p.id = b.project_id WHERE p.key = 'DELTA'", Cancellation);
        var projectless = await session.SingleAsync<long>(
            $"SELECT count(*) FROM project WHERE company_id = '{CompanyC}'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(empty, Is.EqualTo(new[] { "New,Refining,To do,Working,In review,Done" }));
            Assert.That(boards, Is.EqualTo(2));
            Assert.That(projectless, Is.Zero, "the third company has nothing to convert and the migration went through");
        });
    }

    private static async Task<IReadOnlyDictionary<string, long>> CountsAsync(SqlSession session)
    {
        var rows = await session.StringsAsync(
            "SELECT c.id || '=' || count(i.id) FROM company c LEFT JOIN issue i ON i.company_id = c.id WHERE c.slug LIKE 'upg-%' GROUP BY c.id ORDER BY c.id",
            CancellationToken.None);
        return rows.Select(row => row.Split('=')).ToDictionary(parts => parts[0], parts => long.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
    }

    private Task<IReadOnlyList<string>> IssuesOfAsync(SqlSession session, string project) =>
        session.StringsAsync(
            $"""
            SELECT i.title || ' -> ' || s.name
              FROM issue i JOIN issue_status s ON s.id = i.status_id JOIN project p ON p.id = i.project_id
             WHERE p.key = '{project}'
             ORDER BY i.key_seq
            """,
            Cancellation);
}
