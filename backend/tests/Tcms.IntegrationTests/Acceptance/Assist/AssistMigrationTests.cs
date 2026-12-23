using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Assist;

/// <summary>
/// AC5, AC11 and AC22: <c>V24</c> over a <c>V23</c> database, with and without the role <c>tcms_gateway</c>, and its two
/// partial unique indexes. Its own Postgres, because a role belongs to the whole server, so it shares nothing with a
/// fixture running beside it.
/// </summary>
[TestFixture]
public sealed class AssistMigrationTests
{
    private PostgresFixture? postgres;
    private ScratchDatabase? without;
    private ScratchDatabase? with;

    private static CancellationToken Cancellation => TestContext.CurrentContext.CancellationToken;

    private ScratchDatabase Without => without ?? throw new InvalidOperationException("OneTimeSetUp has not run.");

    private ScratchDatabase With => with ?? throw new InvalidOperationException("OneTimeSetUp has not run.");

    [OneTimeSetUp]
    public async Task MigrateTwoDatabasesAcrossV24()
    {
        postgres = await PostgresFixture.StartAsync(NullLoggerFactory.Instance, Cancellation);

        // The run's role script may come to create the role (plan 039 O1); the first database must not have it.
        var main = new AssistProbe(postgres.SuperuserConnectionString);
        await main.ExecuteAsync(
            """
            DO $$ BEGIN
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'tcms_gateway') THEN
                    DROP OWNED BY tcms_gateway; DROP ROLE tcms_gateway;
                END IF;
            END $$
            """,
            Cancellation);
        without = await SeededAcrossV24Async("tcms_v24_without");

        await main.ExecuteAsync("CREATE ROLE tcms_gateway", Cancellation);
        with = await SeededAcrossV24Async("tcms_v24_with");
    }

    [OneTimeTearDown]
    public async Task DropEverything()
    {
        if (without is not null)
        {
            await without.DisposeAsync();
        }

        if (with is not null)
        {
            await with.DisposeAsync();
        }

        if (postgres is not null)
        {
            await postgres.DisposeAsync();
        }
    }

    [Test, Category("AC5"), Category("AC22"), Category("TP-236")]
    public async Task Should_CallExistingTokensApiAndUsersPeople_When_V24Runs()
    {
        var probe = new AssistProbe(Without.SuperuserConnectionString);

        var tokens = await probe.RowsAsync("SELECT purpose, revoked_at FROM api_token", Cancellation);
        var kinds = await probe.RowsAsync(
            "SELECT kind FROM app_user WHERE id <> '10000000-0000-4000-8000-0000000000a1'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(tokens.Select(row => row["purpose"]), Is.EqualTo(new[] { "API" }));
            Assert.That(tokens.Select(row => row["revoked_at"]), Is.All.Null);
            Assert.That(kinds.Select(row => row["kind"]), Is.EqualTo(new[] { "PERSON" }));
        });
    }

    [Category("AC22"), Category("TP-236")]
    [TestCase(false, false)]
    [TestCase(true, true)]
    public async Task Should_GrantTheGatewaySchemaOnlyWhenItsRoleExists(bool roleExisted, bool granted)
    {
        var probe = new AssistProbe((roleExisted ? With : Without).SuperuserConnectionString);

        var rows = await probe.RowsAsync(
            "SELECT coalesce(array_to_string(nspacl, ','), '') AS acl FROM pg_namespace WHERE nspname = 'gateway'", Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(rows[0]["acl"]!.ToString()!.Contains("tcms_gateway=UC/", StringComparison.Ordinal), Is.EqualTo(granted));
    }

    [Category("AC5"), Category("AC11"), Category("TP-237")]
    [TestCase("IN_APP_ASSISTANT", true)]
    [TestCase("IN_APP_ASSISTANT", false)]
    [TestCase("SERVER_AGENT", true)]
    public async Task Should_RefuseASecondLiveAiRow_ButNotAfterARevoke(string purpose, bool pinned)
    {
        var probe = new AssistProbe(Without.SuperuserConnectionString);
        var key = $"{purpose}-{pinned}".Replace('_', '-').ToUpperInvariant();
        const string Insert =
            """
            INSERT INTO api_token (id, company_id, name, owner_id, role_id, project_id, token_prefix, purpose)
            SELECT gen_random_uuid(), p.company_id, gen_random_uuid()::text, u.id, '10000000-0000-4000-8000-000000000008',
                   CASE WHEN @pinned THEN p.id END, 'ai', @purpose
              FROM project p, app_user u WHERE p.key = 'MIG' AND u.canonical_name = 'Migrated Person'
            """;
        (string, object)[] parameters = [("pinned", pinned), ("purpose", purpose)];
        await probe.ExecuteAsync(Insert, Cancellation, parameters);

        Assert.That(
            () => probe.ExecuteAsync(Insert, Cancellation, parameters),
            Throws.InstanceOf<PostgresException>().With.Property(nameof(PostgresException.SqlState)).EqualTo("23505"),
            key);
        await probe.ExecuteAsync("UPDATE api_token SET revoked_at = now() WHERE purpose = @purpose", Cancellation, ("purpose", purpose));
        Assert.That(await probe.ExecuteAsync(Insert, Cancellation, parameters), Is.EqualTo(1));
        await probe.ExecuteAsync("DELETE FROM api_token WHERE purpose = @purpose", Cancellation, ("purpose", purpose));
    }

    private async Task<ScratchDatabase> SeededAcrossV24Async(string name)
    {
        var database = await postgres!.CreateScratchDatabaseAsync(name, Cancellation);
        database.MigrateTo(23, Cancellation);
        await new AssistProbe(database.SuperuserConnectionString).ExecuteAsync(
            """
            INSERT INTO company (id, slug, display_name) VALUES (gen_random_uuid(), 'mig', 'mig');
            INSERT INTO project (id, company_id, key, name, color)
            SELECT gen_random_uuid(), id, 'MIG', 'Migrated', 'project-1' FROM company WHERE slug = 'mig';
            INSERT INTO app_user (id, email, canonical_name) VALUES (gen_random_uuid(), 'mig@example.test', 'Migrated Person');
            INSERT INTO api_token (id, company_id, name, owner_id, role_id, token_prefix)
            SELECT gen_random_uuid(), c.id, 'old assistant', u.id, '10000000-0000-4000-8000-000000000008', 'tcms_old'
              FROM company c, app_user u WHERE c.slug = 'mig' AND u.canonical_name = 'Migrated Person';
            """,
            Cancellation);
        database.MigrateToLatest(Cancellation);
        return database;
    }
}
