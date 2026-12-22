using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What V26 makes the database hold of a release's areas and the split limit (plan 041 B1): one row a part of one release,
/// "No area" included, and the bounds of a part, its name and the limit.
/// </summary>
[TestFixture]
public sealed class ReleaseAreaSchemaTests : InProcessTest
{
    private const string InsertStack =
        """INSERT INTO stack (id, company_id, project_id, name, "position") VALUES (@id, @company, @project, 'Backend', 1)""";

    private const string InsertRelease =
        """
        INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status)
        VALUES (@id, @company, @project, @stack, '1.0.0', '00001.00000.00000.1', 'OPEN')
        """;

    private const string InsertArea =
        """
        INSERT INTO release_area (id, company_id, release_id, area_id, part, name)
        VALUES (@id, @company, @release, NULL, @part, CAST(@name AS text))
        """;

    private Guid company;
    private Guid project;
    private Guid release;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedAProjectWithAnOpenRelease()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.ProjectAsync(company, "AREA", Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        var stack = Ids.NewId();
        release = Ids.NewId();
        await Session.ExecuteAsync(InsertStack, Cancellation, ("id", stack), ("company", company), ("project", project));
        await Session.ExecuteAsync(
            InsertRelease, Cancellation, ("id", release), ("company", company), ("project", project), ("stack", stack));
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private Task AddNoAreaPartAsync(short part, string? name = null) =>
        Session.ExecuteAsync(
            InsertArea,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("release", release),
            ("part", part),
            ("name", (object?)name ?? DBNull.Value));

    [Test]
    public async Task Should_RefuseASecondPartOne_When_TheReleaseHasOneWithNoArea()
    {
        await AddNoAreaPartAsync(1);

        var refusal = Assert.CatchAsync<PostgresException>(() => AddNoAreaPartAsync(1));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_release_area"), "two nulls are one 'No area', not two different areas");
    }

    [Test]
    public async Task Should_AcceptASecondPart_When_TheNumberDiffers()
    {
        await AddNoAreaPartAsync(1);

        await AddNoAreaPartAsync(2);

        Assert.That(
            await Session.SingleAsync<long>("SELECT count(*) FROM release_area WHERE release_id = @release", Cancellation, ("release", release)),
            Is.EqualTo(2));
    }

    [Test]
    public void Should_RefuseThePart_When_ItIsZero()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddNoAreaPartAsync(0));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_area_part"));
    }

    [TestCase("")]
    [TestCase("1234567890123456789012345678901234567890123456789012345678901")]
    public void Should_RefuseTheName_When_ItIsNotOneToSixtyCharacters(string name)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddNoAreaPartAsync(1, name));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_area_name_length"));
    }

    [Test]
    public async Task Should_ReadNine_When_ASettingsRowNamesNoLimit()
    {
        await Session.ExecuteAsync(
            "INSERT INTO project_settings (project_id, company_id) VALUES (@project, @company) ON CONFLICT (project_id) DO NOTHING",
            Cancellation,
            ("project", project),
            ("company", company));

        var limit = await Session.SingleAsync<short>(
            "SELECT release_area_limit FROM project_settings WHERE project_id = @project", Cancellation, ("project", project));

        Assert.That(limit, Is.EqualTo(9));
    }

    [TestCase(0)]
    [TestCase(101)]
    public async Task Should_RefuseTheLimit_When_ItIsOutsideOneToAHundred(int limit)
    {
        await Session.ExecuteAsync(
            "INSERT INTO project_settings (project_id, company_id) VALUES (@project, @company) ON CONFLICT (project_id) DO NOTHING",
            Cancellation,
            ("project", project),
            ("company", company));

        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            "UPDATE project_settings SET release_area_limit = @limit WHERE project_id = @project",
            Cancellation,
            ("limit", limit),
            ("project", project)));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_project_settings_release_area_limit"));
    }
}
