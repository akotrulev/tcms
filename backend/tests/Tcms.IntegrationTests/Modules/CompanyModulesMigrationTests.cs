using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Modules;

/// <summary>
/// <c>V35</c> over a database that already holds a company (plan 050 B1, AC2): that company has all four modules on, a
/// company written afterwards has all four off, and Billing cannot be on without Time and Clients.
/// </summary>
[TestFixture]
public sealed class CompanyModulesMigrationTests : InProcessTest
{
    private const string Switches =
        "SELECT concat_ws(',', time_enabled, staffing_enabled, clients_enabled, billing_enabled) FROM company WHERE slug = @slug";

    private ScratchDatabase? database;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateACompanyAcrossV35()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v35_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(34, Cancellation);
        await InsertAsync("mod-before");
        Database.MigrateToLatest(Cancellation);
        await InsertAsync("mod-after");
    }

    [OneTimeTearDown]
    public async Task DropTheDatabase()
    {
        await Database.DisposeAsync();
    }

    [TestCase("mod-before", "t,t,t,t")]
    [TestCase("mod-after", "f,f,f,f")]
    public async Task Should_SwitchByWhenTheCompanyWasMade_When_V35HasRun(string slug, string expected)
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var switches = await session.SingleAsync<string>(Switches, Cancellation, ("slug", slug));

        Assert.That(switches, Is.EqualTo(expected));
    }

    [TestCase("billing_enabled = true, time_enabled = false, clients_enabled = true")]
    [TestCase("billing_enabled = true, time_enabled = true, clients_enabled = false")]
    public async Task Should_RefuseBilling_When_TimeOrClientsIsOff(string assignment)
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var refusal = Assert.CatchAsync<PostgresException>(
            () => session.ExecuteAsync($"UPDATE company SET {assignment} WHERE slug = 'mod-before'", Cancellation));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_company_billing_needs"));
    }

    private async Task InsertAsync(string slug)
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);
        await session.ExecuteAsync(
            "INSERT INTO company (id, slug, display_name) VALUES (gen_random_uuid(), @slug, @slug)",
            Cancellation,
            ("slug", slug));
    }
}
