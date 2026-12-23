using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What the database holds of a project's digest (plan 049 B1): one row a project, written by the application's role, with a
/// bounded body, a period that ends after it starts and a known payer.
/// </summary>
[TestFixture]
public sealed class ProjectDigestSchemaTests : InProcessTest
{
    private const string InsertDigest =
        """
        INSERT INTO project_digest (id, company_id, project_id, body, period_from, period_to, payer, written_by)
        VALUES (@id, @company, @project, repeat('a', @length),
                TIMESTAMPTZ '2026-01-02 00:00Z', TIMESTAMPTZ '2026-01-02 00:00Z' + make_interval(hours => @hours), @payer, @by)
        """;

    private Guid company;
    private Guid project;
    private Guid user;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedAProject()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "DIG", "Digest", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private Task AddDigestAsync(int length = 1, int hours = 24, string payer = "PERSON") =>
        Session.ExecuteAsync(
            InsertDigest,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("project", project),
            ("length", length),
            ("hours", hours),
            ("payer", payer),
            ("by", user));

    [Test]
    public async Task Should_RefuseASecondDigest_When_TheProjectAlreadyHasOne()
    {
        await AddDigestAsync();

        var refusal = Assert.CatchAsync<PostgresException>(() => AddDigestAsync());

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_project_digest_project"));
    }

    [TestCase(1, "SERVER_AGENT")]
    [TestCase(2000, "PERSON")]
    public void Should_TakeTheDigest_When_ItsBodyAndPayerAreAllowed(int length, string payer)
    {
        Assert.DoesNotThrowAsync(() => AddDigestAsync(length, payer: payer));
    }

    [TestCase(0, 24, "PERSON", "ck_project_digest_body_length")]
    [TestCase(2001, 24, "PERSON", "ck_project_digest_body_length")]
    [TestCase(1, 0, "PERSON", "ck_project_digest_period")]
    [TestCase(1, 24, "NOBODY", "ck_project_digest_payer")]
    public void Should_RefuseTheDigest_When_AColumnIsOutOfBounds(int length, int hours, string payer, string constraint)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddDigestAsync(length, hours, payer));

        Assert.That(refusal.ConstraintName, Is.EqualTo(constraint));
    }
}
