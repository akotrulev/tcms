using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What the database holds of a need between two issues (plan 042 B1): never an issue on itself, and gone with either end.
/// </summary>
[TestFixture]
public sealed class IssueDependencySchemaTests : InProcessTest
{
    private const string InsertStory =
        """
        INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title)
        SELECT @id, @company, @project, @seq, 'NEED-' || @seq, t.id, s.id, 'A story'
          FROM issue_type t, issue_status s
         WHERE t.project_id = @project AND t.name = 'Story' AND s.project_id = @project AND s.position = 0
        """;

    private const string InsertNeed =
        "INSERT INTO issue_dependency (company_id, issue_id, needs_issue_id, created_by) VALUES (@company, @issue, @needs, @by)";

    private const string DeleteIssue = "DELETE FROM issue WHERE id = @id";
    private const string CountNeeds = "SELECT count(*) FROM issue_dependency";

    private Guid company;
    private Guid user;
    private Guid needing;
    private Guid needed;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedAProjectWithTwoStories()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "NEED", "Needs", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        needing = await AddStoryAsync(project, 1);
        needed = await AddStoryAsync(project, 2);
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private async Task<Guid> AddStoryAsync(Guid project, int seq)
    {
        var id = Ids.NewId();
        await Session.ExecuteAsync(
            InsertStory, Cancellation, ("id", id), ("company", company), ("project", project), ("seq", seq));
        return id;
    }

    private Task AddNeedAsync(Guid issue, Guid needs) =>
        Session.ExecuteAsync(
            InsertNeed, Cancellation, ("company", company), ("issue", issue), ("needs", needs), ("by", user));

    [Test]
    public void Should_RefuseTheRow_When_AnIssueNeedsItself()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddNeedAsync(needing, needing));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_issue_dependency_not_itself"));
    }

    [Test]
    public async Task Should_DropTheRow_When_TheNeedingIssueIsDeleted()
    {
        await AddNeedAsync(needing, needed);

        await Session.ExecuteAsync(DeleteIssue, Cancellation, ("id", needing));

        Assert.That(await Session.SingleAsync<long>(CountNeeds, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Should_DropTheRow_When_TheNeededIssueIsDeleted()
    {
        await AddNeedAsync(needing, needed);

        await Session.ExecuteAsync(DeleteIssue, Cancellation, ("id", needed));

        Assert.That(await Session.SingleAsync<long>(CountNeeds, Cancellation), Is.Zero);
    }
}
