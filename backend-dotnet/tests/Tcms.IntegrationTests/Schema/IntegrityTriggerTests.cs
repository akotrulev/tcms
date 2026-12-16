using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// The integrity triggers: a SINGLE classification dimension holds one value per case, a denormalised
/// <c>dimension_id</c> agrees with its value's, and the team hierarchy has no self-parent, no cycle and no
/// parent in another company.
/// Ported from <c>backend/src/test/java/com/tcms/schema/IntegrityTriggerTest.java</c>.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class IntegrityTriggerTests : DotnetOnlyTest
{
    private const string Classify =
        """
        INSERT INTO case_classification (company_id, case_id, value_id, dimension_id)
        SELECT @company, @case, v.id, v.dimension_id
          FROM classification_value v
          JOIN classification_dimension d ON d.id = v.dimension_id
         WHERE d.key = @dimension AND v.name = @value
        """;

    private const string ValuesOnTheCase =
        """
        SELECT v.name FROM case_classification cc
          JOIN classification_value v ON v.id = cc.value_id
          JOIN classification_dimension d ON d.id = cc.dimension_id
         WHERE cc.case_id = @case AND d.key = @dimension ORDER BY v.name
        """;

    private const string InsertTeam = "INSERT INTO team (id, company_id, name) VALUES (@id, @company, @name)";

    private Guid company;
    private Guid otherCompany;
    private Guid testCase;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedAClassifiableCase()
    {
        company = await Seed.CompanyAsync(Cancellation);
        otherCompany = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.ProjectAsync(company, "TRG", Cancellation);
        var suite = await Seed.SuiteAsync(company, project, Cancellation);
        testCase = await Seed.CaseAsync(company, project, suite, "Refund a settled payment", Cancellation);
        await Seed.CompanyDefaultsAsync(company, Cancellation);
        await Seed.ProjectDefaultsAsync(company, project, Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    [Test]
    public async Task Should_RefuseASecondValue_When_TheDimensionIsSingle()
    {
        await Session.ExecuteAsync(Classify, Cancellation, ("company", company), ("case", testCase), ("dimension", "test_type"), ("value", "Functional"));

        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            Classify, Cancellation, ("company", company), ("case", testCase), ("dimension", "test_type"), ("value", "Security")));

        Assert.That(refusal.Message, Does.Contain("already has a value for SINGLE-cardinality dimension"), "a case carrying two Test Types reports under both and inflates the coverage matrix");
        Assert.That(
            await Session.StringsAsync(ValuesOnTheCase, Cancellation, ("case", testCase), ("dimension", "test_type")),
            Is.EqualTo(new[] { "Functional" }),
            $"case {testCase}");
    }

    [Test]
    public async Task Should_AcceptSeveralValues_When_TheDimensionIsMulti()
    {
        await Session.ExecuteAsync(Classify, Cancellation, ("company", company), ("case", testCase), ("dimension", "execution_phase"), ("value", "Smoke"));
        await Session.ExecuteAsync(Classify, Cancellation, ("company", company), ("case", testCase), ("dimension", "execution_phase"), ("value", "Regression"));

        var values = await Session.StringsAsync(ValuesOnTheCase, Cancellation, ("case", testCase), ("dimension", "execution_phase"));

        Assert.That(values, Is.EqualTo(new[] { "Regression", "Smoke" }), "a smoke test is very often also a regression test");
    }

    [Test]
    public async Task Should_RefuseTheRow_When_ItsDimensionDisagreesWithItsValues()
    {
        var levelValue = await Session.SingleAsync<Guid>(
            """
            SELECT v.id FROM classification_value v
              JOIN classification_dimension d ON d.id = v.dimension_id
             WHERE d.key = 'test_level' AND v.name = 'API'
            """,
            Cancellation);
        var phaseDimension = await Session.SingleAsync<Guid>(
            "SELECT id FROM classification_dimension WHERE key = 'execution_phase'", Cancellation);

        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            "INSERT INTO case_classification (company_id, case_id, value_id, dimension_id) VALUES (@company, @case, @value, @dimension)",
            Cancellation,
            ("company", company),
            ("case", testCase),
            ("value", levelValue),
            ("dimension", phaseDimension)));

        Assert.That(refusal.Message, Does.Contain("does not match the value's dimension"));
    }

    [Test]
    public async Task Should_RefuseTheParent_When_ATeamNamesItself()
    {
        var team = Ids.NewId();
        await Session.ExecuteAsync(InsertTeam, Cancellation, ("id", team), ("company", company), ("name", "Self"));

        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync("UPDATE team SET parent_team_id = id WHERE id = @team", Cancellation, ("team", team)));

        Assert.That(refusal.Message, Does.Contain("cannot be its own parent"));
    }

    [Test]
    public async Task Should_AllowNestingAndRefuseTheCycle_When_TwoTeamsWouldParentEachOther()
    {
        var payments = Ids.NewId();
        var checkout = Ids.NewId();
        await Session.ExecuteAsync(InsertTeam, Cancellation, ("id", payments), ("company", company), ("name", "Payments"));
        await Session.ExecuteAsync(InsertTeam, Cancellation, ("id", checkout), ("company", company), ("name", "Checkout"));

        await Session.ExecuteAsync(
            "UPDATE team SET parent_team_id = @parent WHERE id = @team", Cancellation, ("parent", payments), ("team", checkout));
        var parent = await Session.SingleAsync<Guid>("SELECT parent_team_id FROM team WHERE id = @team", Cancellation, ("team", checkout));

        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            "UPDATE team SET parent_team_id = @parent WHERE id = @team", Cancellation, ("parent", checkout), ("team", payments)));

        Assert.Multiple(() =>
        {
            Assert.That(parent, Is.EqualTo(payments), "ordinary nesting must still work");
            Assert.That(refusal.Message, Does.Contain("would create a cycle"), "a cycle breaks the org chart and hangs any recursive query over it");
        });
    }

    [Test]
    public async Task Should_RefuseTheParent_When_ItBelongsToAnotherCompany()
    {
        var parent = Ids.NewId();
        await Session.ExecuteAsync(InsertTeam, Cancellation, ("id", parent), ("company", company), ("name", "Parent In This Company"));
        await using var other = await SqlSession.AppInCompanyAsync(Connections, otherCompany, Cancellation);

        var refusal = Assert.CatchAsync<PostgresException>(() => other.ExecuteAsync(
            "INSERT INTO team (id, company_id, name, parent_team_id) VALUES (@id, @company, 'Foreign child', @parent)",
            Cancellation,
            ("id", Ids.NewId()),
            ("company", otherCompany),
            ("parent", parent)));

        Assert.That(refusal.Message, Does.Contain("is not visible in this company"), "one client's team nested in another's org chart is a leak made of two legitimate rows");
    }
}
