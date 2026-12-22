using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// V25 turns each project's Feature tree into the flat Area list and adds the audiences (plan 040 B1), proved on a
/// database that held a tree before it ran.
/// </summary>
[TestFixture]
public sealed class IssueSortingMigrationTests : InProcessTest
{
    private ScratchDatabase? database;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateAFeatureTreeAcrossV25()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v25_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(24, Cancellation);
        await using (var seed = await SqlSession.SuperuserAsync(Database, Cancellation))
        {
            await seed.ExecuteAsync(
                """
                INSERT INTO company (id, slug, display_name) VALUES (gen_random_uuid(), 'area-a', 'area-a');
                INSERT INTO project (id, company_id, key, name, color)
                SELECT gen_random_uuid(), id, 'ALPHA', 'ALPHA', 'project-1' FROM company WHERE slug = 'area-a';
                INSERT INTO classification_dimension (id, company_id, project_id, key, name, cardinality, hierarchical, position)
                SELECT gen_random_uuid(), company_id, id, 'feature', 'Feature', 'MULTI', true, 3 FROM project;
                WITH feature AS (SELECT id, company_id FROM classification_dimension WHERE key = 'feature'),
                     payments AS (INSERT INTO classification_value (id, company_id, dimension_id, path, name)
                                  SELECT gen_random_uuid(), company_id, id, 'payments', 'Payments' FROM feature RETURNING *),
                     refunds AS (INSERT INTO classification_value (id, company_id, dimension_id, parent_id, path, name)
                                 SELECT gen_random_uuid(), company_id, dimension_id, id, 'payments.refunds', 'Refunds' FROM payments RETURNING *)
                INSERT INTO classification_value (id, company_id, dimension_id, parent_id, path, name, deleted_at)
                SELECT gen_random_uuid(), company_id, dimension_id, id, 'payments.refunds.partial', 'Partial', now() FROM refunds;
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
    public async Task Should_FlattenEveryValueToItsFullPath_When_TheTreeHasThreeLevels()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var values = await session.StringsAsync(
            """
            SELECT v.name || ' | ' || v.path::text || ' | child=' || (v.parent_id IS NOT NULL)
              FROM classification_value v
              JOIN classification_dimension d ON d.id = v.dimension_id
             WHERE d.key = 'area'
             ORDER BY length(v.name)
            """,
            Cancellation);

        Assert.That(values, Is.EqualTo(new[]
        {
            "Payments | payments | child=false",
            "Payments › Refunds | refunds | child=false",
            "Payments › Refunds › Partial | partial | child=false",
        }));
    }

    [Test]
    public async Task Should_RenameFeatureAndAddTheAudiences_When_TheProjectAlreadyExisted()
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var dimensions = await session.StringsAsync(
            """
            SELECT d.key || ' ' || d.name || ' ' || d.applies_to || ' hierarchical=' || d.hierarchical
                   || COALESCE(' ' || string_agg(v.name, ',' ORDER BY v.position) FILTER (WHERE d.key = 'audience'), '')
              FROM classification_dimension d
              LEFT JOIN classification_value v ON v.dimension_id = d.id
             WHERE d.project_id IS NOT NULL
             GROUP BY d.key, d.name, d.applies_to, d.hierarchical, d.position
             ORDER BY d.position
            """,
            Cancellation);

        Assert.That(dimensions, Is.EqualTo(new[]
        {
            "area Area BOTH hierarchical=false",
            "audience Audience ISSUE hierarchical=false Customer facing,Operator facing,Internal",
        }));
    }
}
