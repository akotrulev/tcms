using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What V19 makes the database hold of stacks and their releases (plan 036 B1): one OPEN release per stack, a version unique
/// per stack in any case, the cut and close stamps that match the status, and the "Main" stack every seeded project starts with.
/// </summary>
[TestFixture]
public sealed class StackReleaseSchemaTests : InProcessTest
{
    private const string InsertStack =
        """INSERT INTO stack (id, company_id, project_id, name, "position") VALUES (@id, @company, @project, @name, 1)""";

    private const string InsertRelease =
        """
        INSERT INTO release (id, company_id, project_id, stack_id, version, sort_key, status, cut_at)
        VALUES (@id, @company, @project, @stack, @version, '00001.00000.00000.1', @status, CAST(@cutAt AS timestamptz))
        """;

    private Guid company;
    private Guid project;
    private Guid stack;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedAProjectWithAStack()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.ProjectAsync(company, "STK", Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        stack = await AddStackAsync("Backend");
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private async Task<Guid> AddStackAsync(string name)
    {
        var id = Ids.NewId();
        await Session.ExecuteAsync(
            InsertStack, Cancellation, ("id", id), ("company", company), ("project", project), ("name", name));
        return id;
    }

    private Task AddReleaseAsync(Guid stackId, string version, string status, DateTimeOffset? cutAt) =>
        Session.ExecuteAsync(
            InsertRelease,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("project", project),
            ("stack", stackId),
            ("version", version),
            ("status", status),
            ("cutAt", (object?)cutAt ?? DBNull.Value));

    [Test]
    public async Task Should_RefuseASecondOpenRelease_When_TheStackAlreadyHasOne()
    {
        await AddReleaseAsync(stack, "1.0.0", "OPEN", null);

        var refusal = Assert.CatchAsync<PostgresException>(() => AddReleaseAsync(stack, "1.1.0", "OPEN", null));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_release_open_per_stack"), "two open releases would make 'the' open release ambiguous");
    }

    [Test]
    public async Task Should_AcceptAnOpenRelease_When_TheStacksOtherReleaseIsCut()
    {
        await AddReleaseAsync(stack, "1.0.0", "CUT", new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

        await AddReleaseAsync(stack, "1.1.0", "OPEN", null);

        Assert.That(
            await Session.SingleAsync<long>("SELECT count(*) FROM release WHERE stack_id = @stack", Cancellation, ("stack", stack)),
            Is.EqualTo(2));
    }

    [Test]
    public async Task Should_AcceptAnOpenReleaseEach_When_TwoStacksAreInOneProject()
    {
        var frontend = await AddStackAsync("Frontend");
        await AddReleaseAsync(stack, "1.0.0", "OPEN", null);

        await AddReleaseAsync(frontend, "1.0.0", "OPEN", null);

        Assert.That(
            await Session.SingleAsync<long>("SELECT count(*) FROM release WHERE project_id = @project", Cancellation, ("project", project)),
            Is.EqualTo(2), "the same version in two stacks is two releases");
    }

    [Test]
    public async Task Should_RefuseTheVersion_When_TheStackHasItInAnotherCase()
    {
        await AddReleaseAsync(stack, "2.4-RC", "CUT", new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

        var refusal = Assert.CatchAsync<PostgresException>(() => AddReleaseAsync(stack, "2.4-rc", "OPEN", null));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_release_stack_version"));
    }

    [Test]
    public void Should_RefuseACutReleaseWithoutACutStamp_When_Inserted()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddReleaseAsync(stack, "1.0.0", "CUT", null));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_cut_at"));
    }

    [Test]
    public void Should_RefuseAClosedReleaseWithoutAClosedStamp_When_Inserted()
    {
        var refusal = Assert.CatchAsync<PostgresException>(
            () => AddReleaseAsync(stack, "1.0.0", "CLOSED", new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero)));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_closed_at"));
    }

    [Test]
    public void Should_RefuseTheOldStatuses_When_AReleaseIsInserted()
    {
        var refusal = Assert.CatchAsync<PostgresException>(
            () => AddReleaseAsync(stack, "1.0.0", "PLANNED", new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero)));

        Assert.That(refusal.ConstraintName, Is.EqualTo("release_status_check"));
    }

    [Test]
    public void Should_RefuseTheName_When_ItIsTakenInAnotherCase()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddStackAsync("BACKEND"));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_stack_name"));
    }

    [TestCase("")]
    [TestCase("12345678901234567890123456789012345678901")]
    public void Should_RefuseTheName_When_ItIsNotOneToFortyCharacters(string name)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddStackAsync(name));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_stack_name_length"));
    }

    [Test]
    public async Task Should_SeedAMainStackWithItsOpenRelease_When_ProjectDefaultsAreSeeded()
    {
        var fresh = await Seed.ProjectAsync(company, "FRESH", Cancellation);
        await Seed.CompanyDefaultsAsync(company, Cancellation);
        await Seed.ProjectDefaultsAsync(company, fresh, Cancellation);

        var seeded = await Session.StringsAsync(
            """
            SELECT s.name || ' ' || r.version || ' ' || r.status
              FROM stack s JOIN release r ON r.stack_id = s.id
             WHERE s.project_id = @project
            """,
            Cancellation,
            ("project", fresh));

        Assert.That(seeded, Is.EqualTo(new[] { "Main 1.0.0 OPEN" }));
    }

    [Test]
    public async Task Should_SeedNothingMore_When_ProjectDefaultsAreSeededTwice()
    {
        var fresh = await Seed.ProjectAsync(company, "TWICE", Cancellation);
        await Seed.CompanyDefaultsAsync(company, Cancellation);
        await Seed.ProjectDefaultsAsync(company, fresh, Cancellation);
        await Seed.ProjectDefaultsAsync(company, fresh, Cancellation);

        var releases = await Session.SingleAsync<long>(
            "SELECT count(*) FROM release WHERE project_id = @project", Cancellation, ("project", fresh));

        Assert.That(releases, Is.EqualTo(1), "the stack block is guarded by the project having no stack at all");
    }

    [Test]
    public async Task Should_SeedNoSecondMain_When_TheProjectArchivedItsOnlyStack()
    {
        var fresh = await Seed.ProjectAsync(company, "ARCH", Cancellation);
        await Seed.CompanyDefaultsAsync(company, Cancellation);
        await Seed.ProjectDefaultsAsync(company, fresh, Cancellation);
        await Session.ExecuteAsync("UPDATE stack SET archived_at = now() WHERE project_id = @project", Cancellation, ("project", fresh));

        await Seed.ProjectDefaultsAsync(company, fresh, Cancellation);

        Assert.That(
            await Session.SingleAsync<long>("SELECT count(*) FROM stack WHERE project_id = @project", Cancellation, ("project", fresh)),
            Is.EqualTo(1));
    }
}
