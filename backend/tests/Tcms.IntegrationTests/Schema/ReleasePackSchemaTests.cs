using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// What the database holds of area packs (plan 044 B1): one sheet entry for an issue of a release, the column limits, and a
/// verdict that rests on evidence.
/// </summary>
[TestFixture]
public sealed class ReleasePackSchemaTests : InProcessTest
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
        SELECT @id, @company, @project, 1, 'PACK-1', t.id, s.id, 'A story'
          FROM issue_type t, issue_status s
         WHERE t.project_id = @project AND t.name = 'Story' AND s.project_id = @project AND s.position = 0
        """;

    private const string InsertEntry =
        """
        INSERT INTO release_pack_entry
               (id, company_id, project_id, release_id, issue_id, body, material_version, written_by_id, written_at)
        VALUES (@id, @company, @project, @release, @issue, @body, 'v1', @by, now())
        """;

    private const string InsertEvidenceVerdict =
        """
        INSERT INTO release_check (id, company_id, release_id, issue_id, result, checked, created_by)
        VALUES (@id, @company, @release, @issue, 'PASS', 'EVIDENCE', @by)
        """;

    private Guid company;
    private Guid project;
    private Guid user;
    private Guid release;
    private Guid story;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedACutReleaseAndAStory()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "PACK", "Packs", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        var stack = Ids.NewId();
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

    private Task AddEntryAsync(string body = "Check the total.") =>
        Session.ExecuteAsync(
            InsertEntry,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("project", project),
            ("release", release),
            ("issue", story),
            ("body", body),
            ("by", user));

    [Test]
    public async Task Should_RefuseASecondEntry_When_TheReleaseAlreadyHasOneForTheIssue()
    {
        await AddEntryAsync();

        var refusal = Assert.CatchAsync<PostgresException>(() => AddEntryAsync("Check it again."));

        Assert.That(refusal.ConstraintName, Is.EqualTo("uq_release_pack_entry"));
    }

    [Test]
    public void Should_RefuseTheBody_When_ItIsOverTwentyThousandCharacters()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => AddEntryAsync(new string('a', 20_001)));

        Assert.That(refusal.ConstraintName, Is.EqualTo("ck_release_pack_entry_body_length"));
    }

    [Test]
    public void Should_TakeTheVerdict_When_ItRestsOnEvidence()
    {
        Assert.DoesNotThrowAsync(() => Session.ExecuteAsync(
            InsertEvidenceVerdict,
            Cancellation,
            ("id", Ids.NewId()),
            ("company", company),
            ("release", release),
            ("issue", story),
            ("by", user)));
    }
}
