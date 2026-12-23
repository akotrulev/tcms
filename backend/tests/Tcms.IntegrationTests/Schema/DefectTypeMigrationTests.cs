using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// <c>issue_type.is_defect</c> (plan 046 B1, TP-072): V43 marks the Bug type of every project that exists, in every
/// company, and the restated seed marks a new project's. The migrator is <c>tcms_owner</c> under forced row-level
/// security, so only a database that already holds companies says anything about the back-fill.
/// </summary>
[TestFixture]
public sealed class DefectTypeMigrationTests : InProcessTest
{
    private const string CompanyA = "a4200000-0000-4000-8000-000000000001";
    private const string CompanyB = "a4200000-0000-4000-8000-000000000002";
    private const string ExistingA = "b4200000-0000-4000-8000-000000000001";
    private const string ExistingB = "b4200000-0000-4000-8000-000000000002";
    private const string NewA = "b4200000-0000-4000-8000-000000000003";

    private const string MarkedTypes =
        "SELECT project_id || ' ' || name FROM issue_type WHERE is_defect ORDER BY project_id";

    private ScratchDatabase? database;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task SeedTwoCompaniesBeforeV43AndAProjectAfterIt()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v42_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(42, Cancellation);
        await using var seed = await SqlSession.SuperuserAsync(Database, Cancellation);
        await seed.ExecuteAsync(
            $"""
            INSERT INTO company (id, slug, display_name) VALUES ('{CompanyA}', 'v42-a', 'v42-a'), ('{CompanyB}', 'v42-b', 'v42-b');
            INSERT INTO project (id, company_id, key, name, color) VALUES
                ('{ExistingA}', '{CompanyA}', 'DA', 'DA', 'project-1'), ('{ExistingB}', '{CompanyB}', 'DB', 'DB', 'project-1');
            {SeedDefaults(CompanyA, ExistingA)}
            {SeedDefaults(CompanyB, ExistingB)}
            """,
            Cancellation);

        Database.MigrateToLatest(Cancellation);
        await seed.ExecuteAsync(
            $"""
            INSERT INTO project (id, company_id, key, name, color) VALUES ('{NewA}', '{CompanyA}', 'DN', 'DN', 'project-1');
            {SeedDefaults(CompanyA, NewA)}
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
    public async Task Should_MarkOnlyTheBugType_When_AProjectExistedOrIsNew()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var marked = await session.StringsAsync(MarkedTypes, Cancellation);

        Assert.That(marked, Is.EqualTo(new[] { $"{ExistingA} Bug", $"{ExistingB} Bug", $"{NewA} Bug" }));
    }

    private static string SeedDefaults(string company, string project) =>
        $"""
        SELECT set_config('app.current_company', '{company}', false);
        SELECT tcms_seed_project_defaults('{company}', '{project}');
        """;
}
