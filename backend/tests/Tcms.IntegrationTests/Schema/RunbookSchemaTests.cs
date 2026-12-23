using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What the database holds of runbooks and their runs (plan 045 B1): one runbook for an area, one running run of a part,
/// "No area" included, a result that says what was looked at, and a verdict by a run that names it.
/// </summary>
[TestFixture]
public sealed class RunbookSchemaTests : InProcessTest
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
        SELECT @id, @company, @project, 1, 'RUN-1', t.id, s.id, 'A story'
          FROM issue_type t, issue_status s
         WHERE t.project_id = @project AND t.name = 'Story' AND s.project_id = @project AND s.position = 0
        """;

    private const string InsertRunbook =
        "INSERT INTO runbook (id, company_id, project_id, created_by) VALUES (@id, @company, @project, @by)";

    private const string InsertTest =
        """
        INSERT INTO runbook_test (id, company_id, runbook_id, number, revision_id)
        VALUES (@id, @company, @runbook, 1, @revision)
        """;

    private const string InsertRevision =
        """
        INSERT INTO runbook_revision (id, company_id, runbook_id, test_id, title, body, created_by, by_token)
        VALUES (@id, @company, @runbook, @test, CAST(@title AS text), 'Pay, then refund.', @by, false)
        """;

    private const string InsertRun =
        """
        INSERT INTO runbook_run (id, company_id, project_id, release_id, part, number, status, started_by, build, environment)
        VALUES (@id, @company, @project, @release, @part, @number, @status, @by, 'b1', 'staging')
        """;

    private const string InsertResult =
        """
        INSERT INTO runbook_run_result (id, company_id, run_id, test_id, revision_id, outcome, checked, observed)
        VALUES (@id, @company, @run, @test, @revision, @outcome, CAST(@checked AS text), 'The total was right.')
        """;

    private const string InsertCheckByRun =
        """
        INSERT INTO release_check (id, company_id, release_id, issue_id, result, checked, created_by, run_id, by_run)
        VALUES (@id, @company, @release, @issue, 'PASS', 'SCREEN', @by, CAST(@run AS uuid), true)
        """;

    private Guid company;
    private Guid project;
    private Guid user;
    private Guid release;
    private Guid story;
    private Guid runbook;
    private Guid test;
    private Guid revision;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedACutReleaseAndARunbookWithOneTest()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "RUN", "Runs", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        var stack = Ids.NewId();
        release = Ids.NewId();
        story = Ids.NewId();
        runbook = Ids.NewId();
        test = Ids.NewId();
        revision = Ids.NewId();
        await Session.ExecuteAsync(InsertStack, Cancellation, ("id", stack), ("company", company), ("project", project));
        await Session.ExecuteAsync(
            InsertCutRelease, Cancellation, ("id", release), ("company", company), ("project", project), ("stack", stack));
        await Session.ExecuteAsync(InsertStory, Cancellation, ("id", story), ("company", company), ("project", project));
        await AddRunbookAsync(runbook);
        await Session.ExecuteAsync(
            InsertTest, Cancellation, ("id", test), ("company", company), ("runbook", runbook), ("revision", revision));
        await AddRevisionAsync(revision, test, "Refund a card payment");
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private Task AddRunbookAsync(Guid id) =>
        Session.ExecuteAsync(InsertRunbook, Cancellation, ("id", id), ("company", company), ("project", project), ("by", user));

    private Task AddRevisionAsync(Guid id, Guid? testId, string? title) =>
        Session.ExecuteAsync(
            InsertRevision,
            Cancellation,
            ("id", id),
            ("company", company),
            ("runbook", runbook),
            ("test", (object?)testId ?? DBNull.Value),
            ("title", (object?)title ?? DBNull.Value),
            ("by", user));

    private async Task<Guid> AddRunAsync(string status, int number, short part = 1)
    {
        var run = Ids.NewId();
        await Session.ExecuteAsync(
            InsertRun,
            Cancellation,
            ("id", run),
            ("company", company),
            ("project", project),
            ("release", release),
            ("part", part),
            ("number", number),
            ("status", status),
            ("by", user));
        return run;
    }

    private async Task AddResultAsync(Guid run, string outcome, string? surface) =>
        await Session.ExecuteAsync(
            InsertResult,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("run", run),
            ("test", test),
            ("revision", revision),
            ("outcome", outcome),
            ("checked", (object?)surface ?? DBNull.Value));

    [Test]
    public void Should_RefuseASecondRunbook_When_NoAreaAlreadyHasOne()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddRunbookAsync(Ids.NewId()));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_runbook_area"));
    }

    [Test]
    public async Task Should_RefuseASecondRunningRun_When_ThePartAlreadyHasOne()
    {
        await AddRunAsync("RUNNING", number: 1);

        var refusal = Assert.CatchAsync<PostgresException>(() => AddRunAsync("RUNNING", number: 2));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_runbook_run_running"));
    }

    [Test]
    public async Task Should_TakeARunningRun_When_TheEarlierOneWasAbandonedAndAnotherPartIsRunning()
    {
        await AddRunAsync("ABANDONED", number: 1);
        await AddRunAsync("RUNNING", number: 1, part: 2);

        Assert.DoesNotThrowAsync(() => AddRunAsync("RUNNING", number: 2));
    }

    [Test]
    public async Task Should_RefuseARepeatedNumber_When_ThePartHasARunWithIt()
    {
        await AddRunAsync("ABANDONED", number: 1);

        var refusal = Assert.CatchAsync<PostgresException>(() => AddRunAsync("ABANDONED", number: 1));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_runbook_run_number"));
    }

    [Test]
    public void Should_RefuseAFinishedRun_When_ItHasNoFinishTime()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddRunAsync("FINISHED", number: 1));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_runbook_run_finished"));
    }

    [TestCase("PASSED", null)]
    [TestCase("NOT_RUN", "SCREEN")]
    [TestCase("FAILED", "EVIDENCE")]
    public async Task Should_RefuseTheResult_When_WhatWasLookedAtDoesNotFitItsOutcome(string outcome, string? surface)
    {
        var run = await AddRunAsync("RUNNING", number: 1);

        var refusal = Assert.CatchAsync<PostgresException>(() => AddResultAsync(run, outcome, surface));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_runbook_run_result_checked"));
    }

    [Test]
    public async Task Should_RefuseASecondResult_When_TheRunAlreadyHasOneForTheTest()
    {
        var run = await AddRunAsync("RUNNING", number: 1);
        await AddResultAsync(run, "PASSED", "SCREEN");

        var refusal = Assert.CatchAsync<PostgresException>(() => AddResultAsync(run, "NOT_RUN", null));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_runbook_run_result_test"));
    }

    [TestCase(true, null)]
    [TestCase(false, "Refunds")]
    public void Should_RefuseTheRevision_When_ItsTitleDoesNotFitWhatItIsATextOf(bool ofTheTest, string? title)
    {
        var refusal = Assert.CatchAsync<PostgresException>(
            () => AddRevisionAsync(Ids.NewId(), ofTheTest ? test : null, title));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_runbook_revision_title"));
    }

    [Test]
    public void Should_RefuseTheVerdictByARun_When_ItNamesNone()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            InsertCheckByRun,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("release", release),
            ("issue", story),
            ("by", user),
            ("run", DBNull.Value)));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_check_by_run"));
    }
}
