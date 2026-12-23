using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What the database holds of case suggestions (plan 047 B1): one row for a case on an issue, a reason of 1 to 500
/// characters, and a decision that names who made it.
/// </summary>
[TestFixture]
public sealed class CaseSuggestionSchemaTests : InProcessTest
{
    private const string InsertStory =
        """
        INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title)
        SELECT @id, @company, @project, 1, 'SUG-1', t.id, s.id, 'A story'
          FROM issue_type t, issue_status s
         WHERE t.project_id = @project AND t.name = 'Story' AND s.project_id = @project AND s.position = 0
        """;

    private const string InsertSuggestion =
        """
        INSERT INTO issue_case_suggestion (id, company_id, project_id, issue_id, case_id, reason, status, created_by)
        VALUES (@id, @company, @project, @issue, @case, @reason, @status, @by)
        """;

    private Guid company;
    private Guid project;
    private Guid user;
    private Guid story;
    private Guid suggestedCase;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedAStory()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "SUG", "Suggestions", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        story = Ids.NewId();
        suggestedCase = Ids.NewId();
        await Session.ExecuteAsync(InsertStory, Cancellation, ("id", story), ("company", company), ("project", project));
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private Task SuggestAsync(string reason = "Covers the refund total.", string status = "PENDING") =>
        Session.ExecuteAsync(
            InsertSuggestion,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("project", project),
            ("issue", story),
            ("case", suggestedCase),
            ("reason", reason),
            ("status", status),
            ("by", user));

    [Test]
    public async Task Should_RefuseASecondRow_When_TheCaseIsAlreadySuggestedForTheIssue()
    {
        await SuggestAsync();

        var refusal = Assert.CatchAsync<PostgresException>(() => SuggestAsync("Covers it again."));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_issue_case_suggestion"));
    }

    [TestCase(0)]
    [TestCase(501)]
    public void Should_RefuseTheReason_When_ItIsNotOneToFiveHundredCharacters(int length)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => SuggestAsync(new string('a', length)));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_issue_case_suggestion_reason_length"));
    }

    [Test]
    public void Should_RefuseTheDecision_When_NobodyIsNamedForIt()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => SuggestAsync(status: "ACCEPTED"));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_issue_case_suggestion_decided"));
    }
}
