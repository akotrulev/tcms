using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What the database holds of a verdict, a smoke test and the production mark (plan 043 B1): which result, which surface
/// and which note a row of each kind takes, and no release in production before it is cut.
/// </summary>
[TestFixture]
public sealed class ReleaseCheckSchemaTests : InProcessTest
{
    private const string InsertStack =
        """INSERT INTO stack (id, company_id, project_id, name, "position") VALUES (@id, @company, @project, 'Backend', 1)""";

    private const string InsertCutRelease =
        """
        INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status, cut_at)
        VALUES (@id, @company, @project, @stack, '1.0.0', '00001.00000.00000.1', 'CUT', now())
        """;

    private const string InsertOpenReleaseInProduction =
        """
        INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status, production_at)
        VALUES (@id, @company, @project, @stack, '1.1.0', '00001.00001.00000.1', 'OPEN', now())
        """;

    private const string InsertStory =
        """
        INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title)
        SELECT @id, @company, @project, 1, 'CHECK-1', t.id, s.id, 'A story'
          FROM issue_type t, issue_status s
         WHERE t.project_id = @project AND t.name = 'Story' AND s.project_id = @project AND s.position = 0
        """;

    private const string InsertCheck =
        """
        INSERT INTO release_check (id, company_id, release_id, issue_id, result, checked, note, created_by)
        VALUES (@id, @company, @release, CAST(@issue AS uuid), @result, CAST(@checked AS text), CAST(@note AS text), @by)
        """;

    private Guid company;
    private Guid project;
    private Guid user;
    private Guid stack;
    private Guid release;
    private Guid story;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedACutReleaseAndAStory()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "CHECK", "Checks", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        stack = Ids.NewId();
        release = Ids.NewId();
        story = Ids.NewId();
        await Session.ExecuteAsync(InsertStack, Cancellation, ("id", stack), ("company", company), ("project", project));
        await Session.ExecuteAsync(
            InsertCutRelease, Cancellation, ("id", release), ("company", company), ("project", project), ("stack", stack));
        await Session.ExecuteAsync(InsertStory, Cancellation, ("id", story), ("company", company), ("project", project));
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private Task AddVerdictAsync(string result, string? surface, string? note) => AddCheckAsync(story, result, surface, note);

    private Task AddSmokeTestAsync(string result, string? surface, string? note) => AddCheckAsync(null, result, surface, note);

    private Task AddCheckAsync(Guid? issue, string result, string? surface, string? note) =>
        Session.ExecuteAsync(
            InsertCheck,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("release", release),
            ("issue", (object?)issue ?? DBNull.Value),
            ("result", result),
            ("checked", (object?)surface ?? DBNull.Value),
            ("note", (object?)note ?? DBNull.Value),
            ("by", user));

    [TestCase("PASS", "SCREEN", null)]
    [TestCase("FAIL", "API_ONLY", "The total is wrong.")]
    [TestCase("NOT_TESTED", null, "No device.")]
    [TestCase("CLEARED", null, null)]
    public void Should_TakeTheVerdict_When_ItCarriesWhatItsResultNeeds(string result, string? surface, string? note)
    {
        Assert.DoesNotThrowAsync(() => AddVerdictAsync(result, surface, note));
    }

    [TestCase("PASS", null)]
    [TestCase("FAIL", "The page is blank.")]
    public void Should_TakeTheSmokeTest_When_ItPassesOrFailsWithANote(string result, string? note)
    {
        Assert.DoesNotThrowAsync(() => AddSmokeTestAsync(result, null, note));
    }

    [TestCase("FAIL", "SCREEN", null, "ck_release_check_note")]
    [TestCase("FAIL", "SCREEN", "  ", "ck_release_check_note")]
    [TestCase("NOT_TESTED", null, null, "ck_release_check_note")]
    [TestCase("PASS", null, null, "ck_release_check_checked")]
    [TestCase("PASS", "BOTH", null, "ck_release_check_checked")]
    [TestCase("NOT_TESTED", "SCREEN", "No device.", "ck_release_check_checked")]
    [TestCase("SKIPPED", null, null, "ck_release_check_result")]
    public void Should_RefuseTheVerdict_When_ItBreaksARule(string result, string? surface, string? note, string constraint)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddVerdictAsync(result, surface, note));

        Assert.That(refusal.ConstraintName, Is.EqualTo(constraint));
    }

    [TestCase("NOT_TESTED", null, "No device.", "ck_release_check_result")]
    [TestCase("CLEARED", null, null, "ck_release_check_result")]
    [TestCase("FAIL", null, null, "ck_release_check_note")]
    [TestCase("PASS", "SCREEN", null, "ck_release_check_checked")]
    public void Should_RefuseTheSmokeTest_When_ItBreaksARule(string result, string? surface, string? note, string constraint)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddSmokeTestAsync(result, surface, note));

        Assert.That(refusal.ConstraintName, Is.EqualTo(constraint));
    }

    [Test]
    public void Should_RefuseTheNote_When_ItIsOverTwentyThousandCharacters()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddVerdictAsync("PASS", "SCREEN", new string('a', 20_001)));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_check_note_length"));
    }

    [Test]
    public void Should_RefuseTheProductionMark_When_TheReleaseIsOpen()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            InsertOpenReleaseInProduction,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("project", project),
            ("stack", stack)));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_production_after_cut"));
    }
}
