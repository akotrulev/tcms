using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// V16 over a database that holds grants, tokens and billing rows of the retired roles (plan 034 B1). The migrator is
/// <c>tcms_owner</c> under forced row-level security, so an empty database says nothing about these statements.
/// </summary>
/// <remarks>
/// One scratch database of the run's container, migrated to V15, seeded as the superuser in two companies, then to V16.
/// </remarks>
[TestFixture]
public sealed class TwoProjectRolesMigrationTests : InProcessTest
{
    private const string CompanyA = "a1600000-0000-4000-8000-000000000001";
    private const string CompanyB = "a1600000-0000-4000-8000-000000000002";
    private const string ProjectA = "b1600000-0000-4000-8000-000000000001";
    private const string ProjectB = "b1600000-0000-4000-8000-000000000002";
    private const string UserA = "c1600000-0000-4000-8000-000000000001";
    private const string UserB = "c1600000-0000-4000-8000-000000000002";
    private const string Grantee = "c1600000-0000-4000-8000-000000000003";
    private const string GranteeTeam = "d1600000-0000-4000-8000-000000000001";

    private const string CompanyAdmin = "10000000-0000-4000-8000-000000000002";
    private const string TestLead = "10000000-0000-4000-8000-000000000003";
    private const string TestEngineer = "10000000-0000-4000-8000-000000000004";
    private const string AutomationService = "10000000-0000-4000-8000-000000000005";
    private const string Viewer = "10000000-0000-4000-8000-000000000006";

    private ScratchDatabase? database;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateTwoCompaniesGrantsAcrossV16()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v16_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(15, Cancellation);
        await using (var seed = await SqlSession.SuperuserAsync(Database, Cancellation))
        {
            await seed.ExecuteAsync(
                $"""
                INSERT INTO app_user (id, email, canonical_name, status) VALUES
                    ('{UserA}', 'a@v16.test', 'A Person', 'ACTIVE'), ('{UserB}', 'b@v16.test', 'B Person', 'ACTIVE');
                INSERT INTO company (id, slug, display_name) VALUES ('{CompanyA}', 'v16-a', 'v16-a'), ('{CompanyB}', 'v16-b', 'v16-b');
                INSERT INTO project (id, company_id, key, name, color) VALUES
                    ('{ProjectA}', '{CompanyA}', 'VA', 'VA', 'project-1'), ('{ProjectB}', '{CompanyB}', 'VB', 'VB', 'project-1');
                INSERT INTO role_assignment (id, company_id, role_id, user_id, project_id)
                SELECT gen_random_uuid(), c.company_id, r.role_id::uuid, c.user_id, CASE WHEN r.on_project THEN c.project_id END
                  FROM (VALUES ('{CompanyA}'::uuid, '{UserA}'::uuid, '{ProjectA}'::uuid),
                               ('{CompanyB}'::uuid, '{UserB}'::uuid, '{ProjectB}'::uuid)) AS c(company_id, user_id, project_id)
                 CROSS JOIN (VALUES ('{CompanyAdmin}', false), ('{TestLead}', true), ('{TestEngineer}', true), ('{Viewer}', false))
                       AS r(role_id, on_project);
                INSERT INTO api_token (id, company_id, name, owner_id, role_id, token_prefix)
                SELECT gen_random_uuid(), c.company_id, t.name, c.user_id, t.role_id::uuid, 'tcms_'
                  FROM (VALUES ('{CompanyA}'::uuid, '{UserA}'::uuid), ('{CompanyB}'::uuid, '{UserB}'::uuid)) AS c(company_id, user_id)
                 CROSS JOIN (VALUES ('unused', '{TestEngineer}'), ('used', '{TestLead}'), ('ci', '{AutomationService}')) AS t(name, role_id);
                INSERT INTO audit_event (id, company_id, actor_token_id, action, target_type, target_ids)
                SELECT gen_random_uuid(), company_id, id, 'case.created', 'test_case', ARRAY[gen_random_uuid()]
                  FROM api_token WHERE name = 'used';
                INSERT INTO client (id, company_id, name)
                SELECT gen_random_uuid(), id, 'Client' FROM company WHERE id IN ('{CompanyA}', '{CompanyB}');
                INSERT INTO rate_card (id, company_id, client_id, currency) SELECT gen_random_uuid(), company_id, id, 'EUR' FROM client;
                INSERT INTO rate_card_entry (id, company_id, rate_card_id, scope, role_id, hourly_rate, effective_from)
                SELECT gen_random_uuid(), c.company_id, c.id, r.scope, r.role_id::uuid, 100, DATE '2026-01-01'
                  FROM rate_card c CROSS JOIN (VALUES ('ROLE', '{TestLead}'), ('ALL_ROLES', NULL)) AS r(scope, role_id);
                INSERT INTO invoice (id, company_id, client_id, period_start, period_end, currency)
                SELECT gen_random_uuid(), company_id, id, DATE '2026-01-01', DATE '2026-01-31', 'EUR' FROM client;
                INSERT INTO invoice_line (id, company_id, invoice_id, project_id, scope, role_id, applies_to, hours, rate_applied, amount)
                SELECT gen_random_uuid(), i.company_id, i.id, p.id, 'ROLE', '{TestLead}', 'Test Lead', 2, 100, 200
                  FROM invoice i JOIN project p ON p.company_id = i.company_id;
                """,
                Cancellation);
        }

        Database.MigrateTo(16, Cancellation);
        await using var granted = await SqlSession.SuperuserAsync(Database, Cancellation);
        await granted.ExecuteAsync(
            $"""
            INSERT INTO app_user (id, email, canonical_name, status) VALUES ('{Grantee}', 'g@v16.test', 'G Person', 'ACTIVE');
            INSERT INTO team (id, company_id, name) VALUES ('{GranteeTeam}', '{CompanyA}', 'V16 team');
            INSERT INTO role_assignment (id, company_id, role_id, user_id, team_id, project_id) VALUES
                (gen_random_uuid(), '{CompanyA}', '{RoleIds.Member}', '{Grantee}', NULL, '{ProjectA}'),
                (gen_random_uuid(), '{CompanyA}', '{RoleIds.Member}', '{Grantee}', NULL, NULL),
                (gen_random_uuid(), '{CompanyA}', '{RoleIds.Member}', NULL, '{GranteeTeam}', '{ProjectA}');
            """,
            Cancellation);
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
    public async Task Should_DeleteOnlyTheRetiredGrantsOfEveryCompany_When_V16Runs()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var grants = await session.StringsAsync(
            $"""
            SELECT c.slug || ' ' || r.name FROM role_assignment x JOIN company c ON c.id = x.company_id JOIN role r ON r.id = x.role_id
             WHERE x.user_id IN ('{UserA}', '{UserB}') AND r.name <> 'Member' AND r.name <> 'Manager' ORDER BY 1
            """,
            Cancellation);

        Assert.That(grants, Is.EqualTo(new[] { "v16-a Company Admin", "v16-b Company Admin" }));
    }

    [Test]
    public async Task Should_DeleteAnUnusedTokenAndRevokeOneThatHistoryNames_When_ItsRoleIsRetired()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var tokens = await session.StringsAsync(
            """
            SELECT c.slug || ' ' || t.name || ' ' || r.name || CASE WHEN t.revoked_at IS NULL THEN '' ELSE ' revoked' END
              FROM api_token t JOIN company c ON c.id = t.company_id JOIN role r ON r.id = t.role_id ORDER BY 1
            """,
            Cancellation);

        Assert.That(tokens, Is.EqualTo(new[]
        {
            "v16-a ci Automation Service", "v16-a used Automation Service revoked",
            "v16-b ci Automation Service", "v16-b used Automation Service revoked",
        }));
    }

    [Test]
    public async Task Should_KeepAnInvoiceLinesLabelAndMoney_When_ItsRoleIsRetired()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var lines = await session.StringsAsync(
            "SELECT applies_to || ' ' || amount || ' ' || coalesce(role_id::text, '-') FROM invoice_line", Cancellation);

        Assert.That(lines, Is.EqualTo(new[] { "Test Lead 200.00 -", "Test Lead 200.00 -" }));
    }

    [Test]
    public async Task Should_DropOnlyTheRetiredRolesRung_When_ARateCardPricedIt()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var rungs = await session.StringsAsync("SELECT scope FROM rate_card_entry", Cancellation);

        Assert.That(rungs, Is.EqualTo(new[] { "ALL_ROLES", "ALL_ROLES" }));
    }

    [TestCase("user_id", Grantee, "uq_role_assignment_project_user")]
    [TestCase("team_id", GranteeTeam, "uq_role_assignment_project_team")]
    public async Task Should_RefuseASecondRole_When_TheGranteeHoldsOneOnTheProject(string subject, string grantee, string index)
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var refusal = Assert.CatchAsync<PostgresException>(() => session.ExecuteAsync(
            $"""
            INSERT INTO role_assignment (id, company_id, role_id, {subject}, project_id)
            VALUES (gen_random_uuid(), '{CompanyA}', '{RoleIds.Manager}', '{grantee}', '{ProjectA}')
            """,
            Cancellation));

        Assert.That(refusal.ConstraintName, Is.EqualTo(index));
    }
}
