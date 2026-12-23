using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What the database holds of a finding (plan 046 B1, TP-071): a logged one names its issue, a closed one its reason, a
/// duplicate the finding it repeats, and an open one none of them.
/// </summary>
[TestFixture]
public sealed class FindingSchemaTests : InProcessTest
{
    private const string InsertStack =
        """INSERT INTO stack (id, company_id, project_id, name, "position") VALUES (@id, @company, @project, 'Backend', 1)""";

    private const string InsertCutRelease =
        """
        INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status, cut_at)
        VALUES (@id, @company, @project, @stack, '1.0.0', '00001.00000.00000.1', 'CUT', now())
        """;

    private const string InsertStory =
        """
        INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title)
        SELECT @id, @company, @project, 1, 'FND-1', t.id, s.id, 'A story'
          FROM issue_type t, issue_status s
         WHERE t.project_id = @project AND t.name = 'Story' AND s.project_id = @project AND s.position = 0
        """;

    private const string InsertRun =
        """
        INSERT INTO runbook_run (id, company_id, project_id, release_id, part, number, status, started_by, build, environment)
        VALUES (@id, @company, @project, @release, 1, 1, 'RUNNING', @by, 'b1', 'staging')
        """;

    private const string InsertFinding =
        """
        INSERT INTO release_finding (id, company_id, project_id, release_id, run_id, number, kind, title, created_by, by_token)
        VALUES (@id, @company, @project, @release, @run, 1, 'BUG', 'The total is wrong', @by, false)
        """;

    private const string Log =
        """
        UPDATE release_finding
           SET status = 'LOGGED', outcome = 'NEW_BUG', issue_id = CAST(@issue AS uuid), verified_by = @by, verified_at = now()
         WHERE id = @id
        """;

    private const string Close =
        """
        UPDATE release_finding
           SET status = 'CLOSED', close_reason = CAST(@reason AS text), closed_by = @by, closed_at = now()
         WHERE id = @id
        """;

    private Guid user;
    private Guid story;
    private Guid finding;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedACutReleaseWithOneOpenFinding()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "FND", "Findings", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        var stack = Ids.NewId();
        var release = Ids.NewId();
        var run = Ids.NewId();
        story = Ids.NewId();
        finding = Ids.NewId();
        await Session.ExecuteAsync(InsertStack, Cancellation, ("id", stack), ("company", company), ("project", project));
        await Session.ExecuteAsync(
            InsertCutRelease, Cancellation, ("id", release), ("company", company), ("project", project), ("stack", stack));
        await Session.ExecuteAsync(InsertStory, Cancellation, ("id", story), ("company", company), ("project", project));
        await Session.ExecuteAsync(
            InsertRun, Cancellation, ("id", run), ("company", company), ("project", project), ("release", release), ("by", user));
        await Session.ExecuteAsync(
            InsertFinding,
            Cancellation,
            ("id", finding),
            ("company", company),
            ("project", project),
            ("release", release),
            ("run", run),
            ("by", user));
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private Task LogAsync(Guid? issue) =>
        Session.ExecuteAsync(Log, Cancellation, ("id", finding), ("issue", (object?)issue ?? DBNull.Value), ("by", user));

    private Task CloseAsync(string? reason) =>
        Session.ExecuteAsync(Close, Cancellation, ("id", finding), ("reason", (object?)reason ?? DBNull.Value), ("by", user));

    [Test]
    public async Task Should_StartOpenAtMediumAndRowVersionOne_When_OnlyTheRequiredColumnsAreGiven()
    {
        var stored = await Session.SingleAsync<string>(
            "SELECT status || ' ' || severity || ' ' || row_version FROM release_finding WHERE id = @id",
            Cancellation,
            ("id", finding));

        Assert.That(stored, Is.EqualTo("OPEN MEDIUM 1"));
    }

    [Test]
    public void Should_TakeALoggedFinding_When_ItNamesItsIssue() =>
        Assert.DoesNotThrowAsync(() => LogAsync(story));

    [Test]
    public void Should_RefuseALoggedFinding_When_ItNamesNoIssue()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => LogAsync(null));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_finding_logged"));
    }

    [Test]
    public void Should_RefuseAClosedFinding_When_ItGivesNoReason()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => CloseAsync(null));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_finding_closed"));
    }

    [Test]
    public void Should_RefuseADuplicate_When_ItNamesNoOtherFinding()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => CloseAsync("DUPLICATE"));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_finding_duplicate"));
    }
}
