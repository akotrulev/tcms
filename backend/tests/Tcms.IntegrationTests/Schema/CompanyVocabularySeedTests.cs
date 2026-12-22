using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// The per-company provisioning functions, <c>tcms_seed_company_defaults</c> and <c>tcms_seed_project_defaults</c>:
/// what they seed, that re-running them adds nothing, and that they refuse a company other than the session's.
/// Ported from <c>backend/src/test/java/com/tcms/schema/CompanyVocabularySeedTest.java</c>.
/// </summary>
[TestFixture]
public sealed class CompanyVocabularySeedTests : InProcessTest
{
    private Guid acme;
    private Guid globex;
    private Guid acmeProject;
    private SqlSession? acmeSession;

    private SqlSession AcmeSession => acmeSession ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedACompanyWithAProject()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        globex = await Seed.CompanyAsync(Cancellation);
        acmeProject = await Seed.ProjectAsync(acme, "OLB", Cancellation);
        acmeSession = await SqlSession.AppInCompanyAsync(Connections, acme, Cancellation);
        await AcmeSession.ExecuteAsync("SELECT tcms_seed_company_defaults(@company)", Cancellation, ("company", acme));
        await AcmeSession.ExecuteAsync(
            "SELECT tcms_seed_project_defaults(@company, @project)", Cancellation, ("company", acme), ("project", acmeProject));
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await AcmeSession.DisposeAsync();
    }

    [Test]
    public async Task Should_SeedThreeLockedCompanyDimensions_When_ACompanyIsProvisioned()
    {
        var dimensions = await AcmeSession.StringsAsync(
            """
            SELECT d.key || ' ' || d.cardinality || ' locked=' || d.locked
                   || ' hierarchical=' || d.hierarchical || ' values=' || count(v.id)
              FROM classification_dimension d
              LEFT JOIN classification_value v ON v.dimension_id = d.id
             WHERE d.project_id IS NULL
             GROUP BY d.key, d.cardinality, d.locked, d.hierarchical, d.position
             ORDER BY d.position
            """,
            Cancellation);

        Assert.That(dimensions, Is.EqualTo(new[]
        {
            "test_type SINGLE locked=true hierarchical=false values=8",
            "test_level SINGLE locked=true hierarchical=false values=7",
            "execution_phase MULTI locked=true hierarchical=false values=5",
        }), "Test Type and Test Level are separate SINGLE axes (plan §6d)");
    }

    [Test]
    public async Task Should_SeedAnEmptyAreaListAndThreeAudiences_When_AProjectIsProvisioned()
    {
        var dimensions = await AcmeSession.StringsAsync(
            """
            SELECT d.key || ' ' || d.cardinality || ' locked=' || d.locked
                   || ' hierarchical=' || d.hierarchical || ' values=' || count(v.id)
              FROM classification_dimension d
              LEFT JOIN classification_value v ON v.dimension_id = d.id
             WHERE d.project_id = @project
             GROUP BY d.key, d.cardinality, d.locked, d.hierarchical, d.position
             ORDER BY d.position
            """,
            Cancellation,
            ("project", acmeProject));

        Assert.That(dimensions, Is.EqualTo(new[]
        {
            "area MULTI locked=false hierarchical=false values=0",
            "audience SINGLE locked=false hierarchical=false values=3",
        }), "Area and Audience are per-project, flat and editable; Area is seeded empty");
    }

    [Test]
    public async Task Should_SlugTheLtreePath_When_AValueNameHasPunctuation()
    {
        var paths = await AcmeSession.StringsAsync(
            """
            SELECT v.name || ' -> ' || v.path::text FROM classification_value v
              JOIN classification_dimension d ON d.id = v.dimension_id
             WHERE d.key = 'test_level' AND v.name = 'UI / E2E'
            """,
            Cancellation);

        Assert.That(paths, Is.EqualTo(new[] { "UI / E2E -> ui_e2e" }));
    }

    [Test]
    public async Task Should_SeedTheSevenDefaultStatuses_When_AProjectIsProvisioned()
    {
        var statuses = await AcmeSession.StringsAsync(
            """
            SELECT name || ' ' || kind || ' final=' || is_final || ' pass=' || counts_as_pass
              FROM case_status WHERE project_id = @project ORDER BY position
            """,
            Cancellation,
            ("project", acmeProject));

        Assert.That(statuses, Is.EqualTo(new[]
        {
            "Passed PASSED final=true pass=true",
            "Failed FAILED final=true pass=false",
            "Blocked BLOCKED final=true pass=false",
            "Skipped SKIPPED final=true pass=false",
            "Retest RETEST final=false pass=false",
            "Untested UNTESTED final=false pass=false",
            "WIP WIP final=false pass=false",
        }), "kind lets reporting aggregate custom statuses; counts_as_pass is separate from it");
    }

    [Test]
    public async Task Should_SeedExactlyOneDefaultConfiguration_When_AProjectIsProvisioned()
    {
        var defaults = await AcmeSession.StringsAsync(
            "SELECT name FROM configuration WHERE project_id = @project AND is_default", Cancellation, ("project", acmeProject));

        Assert.That(defaults, Is.EqualTo(new[] { "Default" }), "a run with no environment points at this, never at NULL");
    }

    [Test]
    public async Task Should_AddNothing_When_BothFunctionsRunAgain()
    {
        var before = await AcmeSession.StringsAsync(VocabularyCounts, Cancellation);

        await AcmeSession.ExecuteAsync("SELECT tcms_seed_company_defaults(@company)", Cancellation, ("company", acme));
        await AcmeSession.ExecuteAsync(
            "SELECT tcms_seed_project_defaults(@company, @project)", Cancellation, ("company", acme), ("project", acmeProject));
        var after = await AcmeSession.StringsAsync(VocabularyCounts, Cancellation);

        Assert.That(after, Is.EqualTo(before), $"company {acme} re-provisioned");
    }

    [Test]
    public async Task Should_RefuseToSeed_When_NoCompanyContextIsActive()
    {
        await using var noContext = await SqlSession.AppAsync(Connections, Cancellation);

        var refusal = Assert.CatchAsync<PostgresException>(() => noContext.ExecuteAsync("SELECT tcms_seed_company_defaults(@company)", Cancellation, ("company", globex)));

        Assert.That(refusal.Message, Does.Contain("no company context is active"));
    }

    [Test]
    public void Should_RefuseToSeed_When_TheCompanyIsNotTheActiveOne()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AcmeSession.ExecuteAsync("SELECT tcms_seed_company_defaults(@company)", Cancellation, ("company", globex)));

        Assert.That(refusal.Message, Does.Contain("RLS would hide every row written"));
    }

    [Test]
    public async Task Should_LeaveTheOtherCompanysCopyAlone_When_OneCompanyRenamesAValue()
    {
        await using var globexSession = await SqlSession.AppInCompanyAsync(Connections, globex, Cancellation);
        await globexSession.ExecuteAsync("SELECT tcms_seed_company_defaults(@company)", Cancellation, ("company", globex));

        await globexSession.ExecuteAsync(
            "UPDATE classification_value SET name = 'Cross-browser' WHERE name = 'Compatibility'", Cancellation);
        var globexSees = await globexSession.StringsAsync(RenamedValues, Cancellation);
        var acmeSees = await AcmeSession.StringsAsync(RenamedValues, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(globexSees, Is.EqualTo(new[] { "Cross-browser" }), $"company {globex} sees its own rename");
            Assert.That(acmeSees, Is.EqualTo(new[] { "Compatibility" }),
                $"company {acme}: the UPDATE carried no company predicate, so RLS alone scoped it");
        });
    }

    [Test]
    public async Task Should_RefuseToSeedAProject_When_ItBelongsToAnotherCompany()
    {
        await using var globexSession = await SqlSession.AppInCompanyAsync(Connections, globex, Cancellation);

        var refusal = Assert.CatchAsync<PostgresException>(() => globexSession.ExecuteAsync(
            "SELECT tcms_seed_project_defaults(@company, @project)", Cancellation, ("company", globex), ("project", acmeProject)));

        Assert.That(refusal.Message, Does.Contain("is not visible in company"), "under RLS an unreachable project is indistinguishable from a missing one");
    }

    private const string VocabularyCounts =
        """
        SELECT 'classification_dimension ' || count(*) FROM classification_dimension
        UNION ALL SELECT 'classification_value ' || count(*) FROM classification_value
        UNION ALL SELECT 'case_status ' || count(*) FROM case_status
        UNION ALL SELECT 'configuration ' || count(*) FROM configuration
        """;

    private const string RenamedValues =
        "SELECT name FROM classification_value WHERE name IN ('Compatibility', 'Cross-browser') ORDER BY name";
}
