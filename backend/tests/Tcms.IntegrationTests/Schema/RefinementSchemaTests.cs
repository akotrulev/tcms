using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What the database holds of story refinement (plan 048 B1): one proposal for a round of an issue, the column limits, a type
/// for a proposed issue alone, and a decision recorded exactly on a decided item.
/// </summary>
[TestFixture]
public sealed class RefinementSchemaTests : InProcessTest
{
    private const string InsertStory =
        """
        INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title)
        SELECT @id, @company, @project, 1, 'REF-1', t.id, s.id, 'A story'
          FROM issue_type t, issue_status s
         WHERE t.project_id = @project AND t.name = 'Story' AND s.project_id = @project AND s.position = 0
        """;

    private const string InsertProposal =
        """
        INSERT INTO refinement_proposal (id, company_id, project_id, issue_id, round, questions, created_by)
        VALUES (@id, @company, @project, @issue, @round, @questions::jsonb, @by)
        """;

    private const string InsertItem =
        """
        INSERT INTO refinement_item
               (id, company_id, proposal_id, issue_id, kind, "position", title, type_id, criteria, status, decided_at, decided_by)
        SELECT @id, @company, @proposal, @issue, @kind, 0, 'Show the total',
               (SELECT id FROM issue_type WHERE project_id = @project AND name = 'Task' AND @typed),
               @criteria::jsonb, @status,
               CASE WHEN @decided THEN now() END,
               CASE WHEN @decided THEN @by::uuid END
        """;

    private Guid company;
    private Guid project;
    private Guid user;
    private Guid story;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedAStory()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "REF", "Refinement", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        story = Ids.NewId();
        await Session.ExecuteAsync(InsertStory, Cancellation, ("id", story), ("company", company), ("project", project));
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    private async Task<Guid> AddProposalAsync(int round = 1, string questions = "[]")
    {
        var id = Ids.NewId();
        await Session.ExecuteAsync(
            InsertProposal,
            Cancellation,
            ("id", id),
            ("company", company),
            ("project", project),
            ("issue", story),
            ("round", round),
            ("questions", questions),
            ("by", user));
        return id;
    }

    private async Task AddItemAsync(
        string kind = "CRITERION", bool typed = false, string status = "PENDING", bool decided = false, int criteria = 0)
    {
        var proposal = await AddProposalAsync();
        await Session.ExecuteAsync(
            InsertItem,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("project", project),
            ("proposal", proposal),
            ("issue", story),
            ("kind", kind),
            ("typed", typed),
            ("status", status),
            ("decided", decided),
            ("criteria", Strings(criteria)),
            ("by", user));
    }

    private static string Strings(int count) => $"[{string.Join(',', Enumerable.Repeat("\"a\"", count))}]";

    [Test]
    public async Task Should_RefuseASecondProposal_When_TheIssueAlreadyHasThatRound()
    {
        await AddProposalAsync(round: 1);

        var refusal = Assert.CatchAsync<PostgresException>(() => AddProposalAsync(round: 1));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_refinement_proposal_round"));
    }

    [Test]
    public async Task Should_TakeTheProposal_When_ItsRoundIsTheNext()
    {
        await AddProposalAsync(round: 1);

        Assert.DoesNotThrowAsync(() => AddProposalAsync(round: 2));
    }

    [TestCase("{}")]
    [TestCase("""["a","a","a","a","a","a","a","a","a","a","a"]""")]
    public void Should_RefuseTheQuestions_When_TheyAreNotAListOfTenAtMost(string questions)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddProposalAsync(questions: questions));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_refinement_proposal_questions"));
    }

    [TestCase("CRITERION", false, "PENDING", false)]
    [TestCase("ISSUE", true, "SUPERSEDED", false)]
    [TestCase("ISSUE", true, "ACCEPTED", true)]
    [TestCase("CRITERION", false, "REJECTED", true)]
    public void Should_TakeTheItem_When_ItsTypeAndDecisionMatch(string kind, bool typed, string status, bool decided)
    {
        Assert.DoesNotThrowAsync(() => AddItemAsync(kind, typed, status, decided));
    }

    [TestCase("CRITERION", true)]
    [TestCase("ISSUE", false)]
    public void Should_RefuseTheItem_When_ItsTypeDoesNotMatchItsKind(string kind, bool typed)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddItemAsync(kind, typed));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_refinement_item_type"));
    }

    [TestCase("ACCEPTED", false)]
    [TestCase("REJECTED", false)]
    [TestCase("PENDING", true)]
    [TestCase("SUPERSEDED", true)]
    public void Should_RefuseTheItem_When_ItsDecisionDoesNotMatchItsStatus(string status, bool decided)
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddItemAsync(status: status, decided: decided));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_refinement_item_decided"));
    }

    [Test]
    public void Should_RefuseTheItem_When_ItHoldsMoreThanEightCriteria()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddItemAsync("ISSUE", typed: true, criteria: 9));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_refinement_item_criteria"));
    }
}
