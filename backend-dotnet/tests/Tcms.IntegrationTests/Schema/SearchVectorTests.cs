using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// The full-text vectors: <c>test_case</c>'s and <c>condition</c>'s are generated, weighted and GIN-indexed;
/// <c>doc_page</c>'s is maintained by triggers from the page and its blocks, through insert, edit and delete.
/// Ported from <c>backend/src/test/java/com/tcms/schema/SearchVectorTest.java</c>.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SearchVectorTests : DotnetOnlyTest
{
    private const string InsertCase =
        """
        INSERT INTO test_case (id, company_id, project_id, suite_id, key, key_seq, title, description, objective)
        VALUES (@id, @company, @project, @suite, @key, @seq, @title, @description, @objective)
        """;

    private const string InsertPage =
        """
        INSERT INTO doc_page (id, company_id, space_id, project_id, key, key_seq, path, slug, title)
        VALUES (@id, @company, @space, @project, @key, @seq, CAST(@slug AS ltree), @slug, @title)
        """;

    private const string InsertBlock =
        """
        INSERT INTO doc_block (id, company_id, page_id, position, block_type, content)
        VALUES (@id, @company, @page, 0, @type, CAST(@content AS jsonb))
        """;

    private Guid company;
    private Guid project;
    private Guid suite;
    private Guid space;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    private CatalogProbe Catalog => new(Connections);

    [SetUp]
    public async Task SeedAProjectWithASuiteAndADocSpace()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.ProjectAsync(company, "SRCH", Cancellation);
        suite = await Seed.SuiteAsync(company, project, Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        space = Ids.NewId();
        await Session.ExecuteAsync(
            "INSERT INTO doc_space (id, company_id, project_id, name) VALUES (@id, @company, @project, 'Handbook')",
            Cancellation,
            ("id", space),
            ("company", company),
            ("project", project));
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    [Test]
    public async Task Should_GenerateAWeightedIndexedVector_When_ACaseIsInserted()
    {
        var testCase = Ids.NewId();
        await Session.ExecuteAsync(
            InsertCase,
            Cancellation,
            ("id", testCase),
            ("company", company),
            ("project", project),
            ("suite", suite),
            ("key", "TC-1"),
            ("seq", 1L),
            ("title", "Partial refund of a settled card payment"),
            ("description", "The gateway returns a partial capture receipt"),
            ("objective", "Prove settlement adjusts"));

        var vector = await CaseVectorAsync(testCase);
        var generated = await Catalog.IsGeneratedAsync("test_case", "search_vector", Cancellation);
        var indexes = await Catalog.IndexNamesAsync("test_case", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(vector, Does.Contain("'refund':2A").And.Contain("'payment':7A"), "title terms carry weight A");
            Assert.That(vector, Does.Contain("'gateway':9B").And.Contain("'settlement'"),
                "description and objective carry weight B; an unweighted vector ranks wrong forever");
            Assert.That(generated, Is.EqualTo("ALWAYS"), "test_case.search_vector must stay GENERATED");
            Assert.That(indexes, Does.Contain("test_case_search_idx"), "a search_vector with no GIN index sequential-scans");
        });
    }

    [Test]
    public async Task Should_FollowTheTitle_When_ACaseIsUpdated()
    {
        var testCase = Ids.NewId();
        await Session.ExecuteAsync(
            InsertCase,
            Cancellation,
            ("id", testCase),
            ("company", company),
            ("project", project),
            ("suite", suite),
            ("key", "TC-2"),
            ("seq", 2L),
            ("title", "Chargeback reconciliation"),
            ("description", DBNull.Value),
            ("objective", DBNull.Value));

        await Session.ExecuteAsync("UPDATE test_case SET title = 'Dispute reconciliation' WHERE id = @id", Cancellation, ("id", testCase));
        var vector = await CaseVectorAsync(testCase);

        Assert.That(vector, Does.Contain("'disput':1A").And.Not.Contain("chargeback"), "the old title is gone, not merely joined");
    }

    [Test]
    public async Task Should_IndexStringLeavesOnly_When_AConditionBodyIsJson()
    {
        var condition = Ids.NewId();
        await Session.ExecuteAsync(
            """
            INSERT INTO condition (id, company_id, project_id, title, type, body)
            VALUES (@id, @company, @project, 'Log in as standard user', 'PRE',
                    '{"steps":[{"action":"Enter valid credentials"}]}'::jsonb)
            """,
            Cancellation,
            ("id", condition),
            ("company", company),
            ("project", project));

        var vector = await Session.SingleAsync<string>(
            "SELECT search_vector::text FROM condition WHERE id = @id", Cancellation, ("id", condition));

        Assert.Multiple(() =>
        {
            Assert.That(vector, Does.Contain("'log':1A"), "title at A");
            Assert.That(vector, Does.Contain("'credenti':8B"), "body strings at B");
            Assert.That(vector, Does.Not.Contain("'action'").And.Not.Contain("'step'"),
                "JSON keys in every row would make every query match everything");
        });
    }

    [Test]
    public async Task Should_MaintainThePageVectorFromItsBlocks_When_ABlockIsInsertedEditedAndDeleted()
    {
        var page = Ids.NewId();
        var block = Ids.NewId();
        await Session.ExecuteAsync(
            InsertPage, Cancellation, ("id", page), ("company", company), ("space", space), ("project", project),
            ("key", "DOC-1"), ("seq", 1L), ("slug", "refunds"), ("title", "Refund policy"));
        var titleOnly = await PageVectorAsync(page);

        await Session.ExecuteAsync(
            InsertBlock, Cancellation, ("id", block), ("company", company), ("page", page), ("type", "paragraph"),
            ("content", """{"text":"Partial refunds settle overnight"}"""));
        var withBlock = await PageVectorAsync(page);
        await Session.ExecuteAsync(
            "UPDATE doc_block SET content = CAST(@content AS jsonb) WHERE id = @id",
            Cancellation,
            ("content", """{"text":"Refunds are irreversible"}"""),
            ("id", block));
        var edited = await PageVectorAsync(page);
        await Session.ExecuteAsync("DELETE FROM doc_block WHERE id = @id", Cancellation, ("id", block));
        var deleted = await PageVectorAsync(page);

        Assert.Multiple(() =>
        {
            Assert.That(titleOnly, Does.Contain("'refund':1A").And.Not.Contain("B"), "the title alone");
            Assert.That(withBlock, Does.Contain("'overnight':6B"), "block content arrives at B through the block-side trigger");
            Assert.That(edited, Does.Contain("'irrevers'").And.Not.Contain("overnight"), "an edit replaces its terms");
            Assert.That(deleted, Does.Contain("'refund':1A").And.Not.Contain("irrevers"), "a deleted block's text stops matching");
        });
    }

    [Test]
    public async Task Should_IndexTheCells_When_ABlockIsATable()
    {
        var page = Ids.NewId();
        await Session.ExecuteAsync(
            InsertPage, Cancellation, ("id", page), ("company", company), ("space", space), ("project", project),
            ("key", "DOC-3"), ("seq", 3L), ("slug", "limits"), ("title", "Transfer limits"));

        await Session.ExecuteAsync(
            InsertBlock, Cancellation, ("id", Ids.NewId()), ("company", company), ("page", page), ("type", "table"),
            ("content", """{"text":"Limits by tier","rows":[["Tier","Ceiling"],["Platinum","unlimited"]]}"""));
        var vector = await PageVectorAsync(page);

        Assert.Multiple(() =>
        {
            Assert.That(vector, Does.Contain("'limit'"), "the caption");
            Assert.That(vector, Does.Contain("'ceil'"), "a header cell");
            Assert.That(vector, Does.Contain("'platinum'"), "a body cell");
        });
    }

    [Test]
    public async Task Should_KeepTheBlockTerms_When_APageIsRetitled()
    {
        var page = Ids.NewId();
        await Session.ExecuteAsync(
            InsertPage, Cancellation, ("id", page), ("company", company), ("space", space), ("project", project),
            ("key", "DOC-2"), ("seq", 2L), ("slug", "settlement"), ("title", "Settlement windows"));
        await Session.ExecuteAsync(
            InsertBlock, Cancellation, ("id", Ids.NewId()), ("company", company), ("page", page), ("type", "paragraph"),
            ("content", """{"text":"Batches close at midnight UTC"}"""));

        await Session.ExecuteAsync(
            "UPDATE doc_page SET title = 'Settlement and cutoff windows' WHERE id = @id", Cancellation, ("id", page));
        var vector = await PageVectorAsync(page);

        Assert.That(vector, Does.Contain("'cutoff'").And.Contain("'midnight'"),
            "the page-side trigger recomputes from the blocks, not from the new title alone");
    }

    [Test]
    public async Task Should_KeepDocPageOnTriggers_When_EverySearchTableHasItsIndex()
    {
        var generated = await Catalog.IsGeneratedAsync("doc_page", "search_vector", Cancellation);
        var conditionIndexes = await Catalog.IndexNamesAsync("condition", Cancellation);
        var sharedStepIndexes = await Catalog.IndexNamesAsync("shared_step", Cancellation);
        var pageIndexes = await Catalog.IndexNamesAsync("doc_page", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(generated, Is.EqualTo("NEVER"), "a generated column reads only its own row: doc search would be titles only");
            Assert.That(conditionIndexes, Does.Contain("condition_search_idx"));
            Assert.That(sharedStepIndexes, Does.Contain("shared_step_search_idx"));
            Assert.That(pageIndexes, Does.Contain("doc_page_search_idx"));
        });
    }

    private Task<string> CaseVectorAsync(Guid testCase) =>
        Session.SingleAsync<string>("SELECT search_vector::text FROM test_case WHERE id = @id", Cancellation, ("id", testCase));

    private Task<string> PageVectorAsync(Guid page) =>
        Session.SingleAsync<string>("SELECT search_vector::text FROM doc_page WHERE id = @id", Cancellation, ("id", page));
}
