using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// TP-212 (plan 039 S1): the role <c>tcms_gateway</c> reaches schema <c>gateway</c> and nothing of the product. Its own
/// Postgres, because a role belongs to the whole server.
/// </summary>
[TestFixture]
[NonParallelizable]
[Category("AC9"), Category("AC23"), Category("TP-212")]
public sealed class GatewayRoleTests
{
    private PostgresFixture? postgres;
    private ScratchDatabase? database;

    private static CancellationToken Cancellation => TestContext.CurrentContext.CancellationToken;

    private AssistProbe Probe =>
        new((database ?? throw new InvalidOperationException("OneTimeSetUp has not run.")).SuperuserConnectionString);

    [OneTimeSetUp]
    public async Task MigrateWithTheRole()
    {
        postgres = await PostgresFixture.StartAsync(NullLoggerFactory.Instance, Cancellation);
        await new AssistProbe(postgres.SuperuserConnectionString).ExecuteAsync(
            """
            DO $$ BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'tcms_gateway') THEN
                    CREATE ROLE tcms_gateway;
                END IF;
            END $$
            """,
            Cancellation);
        database = await postgres.CreateScratchDatabaseAsync("tcms_gateway_role", Cancellation);
        database.MigrateToLatest(Cancellation);
    }

    [OneTimeTearDown]
    public async Task DropEverything()
    {
        if (database is not null)
        {
            await database.DisposeAsync();
        }

        if (postgres is not null)
        {
            await postgres.DisposeAsync();
        }
    }

    [TestCase("app_user")]
    [TestCase("api_token")]
    [TestCase("server_agent")]
    public void Should_RefuseTheRead_When_TheGatewayRoleSelects(string table) =>
        Assert.That(
            () => Probe.ExecuteAsync($"SET ROLE tcms_gateway; SELECT * FROM public.{table}", Cancellation),
            Throws.InstanceOf<PostgresException>()
                .With.Property(nameof(PostgresException.SqlState)).EqualTo(PostgresErrorCodes.InsufficientPrivilege));

    [Test]
    public async Task Should_HoldNoPrivilegeOutsideItsSchema()
    {
        var reachable = await Probe.RowsAsync(
            """
            SELECT n.nspname || '.' || c.relname AS name
              FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
             WHERE n.nspname NOT IN ('gateway', 'information_schema') AND n.nspname NOT LIKE 'pg\_%'
               AND c.relkind IN ('r', 'p', 'v', 'm', 'f')
               AND (has_table_privilege('tcms_gateway', c.oid, 'SELECT, INSERT, UPDATE, DELETE, TRUNCATE')
                    OR has_any_column_privilege('tcms_gateway', c.oid, 'SELECT, INSERT, UPDATE'))
            UNION ALL
            SELECT 'function ' || p.proname
              FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
             WHERE p.prosecdef AND n.nspname = 'public' AND has_function_privilege('tcms_gateway', p.oid, 'EXECUTE')
            """,
            Cancellation);

        Assert.That(reachable.Select(row => row["name"]), Is.Empty);
    }
}
