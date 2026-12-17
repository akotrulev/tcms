using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>
/// The composed case query, read as the SQL it becomes. What an integration test cannot see from a result: that <c>%</c> and
/// <c>_</c> are escaped, that the text key is never the sort key, and that the <c>search_vector</c> is never touched (plan 027 D3).
/// </summary>
[TestFixture]
public sealed class CaseSqlTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000c001");

    private static CaseQuery Query(string? q = null, string? sort = null, IEnumerable<string>? tags = null, IEnumerable<HealthSignal>? health = null,
        string? releaseVersion = null) =>
        new(q, null, null, null, null, null, null, null, null, null, health, tags, false, releaseVersion, 0, CaseQuery.DefaultSize, sort);

    private static CaseScope ProjectScope(Guid? suite = null) =>
        new([Project], null, suite is { } id ? [id] : [], true, true, null, null, null);

    private static Task<string> Sql(CaseQuery request, CaseScope scope, string? sort = null) =>
        CaseSql.Of(db => db.Matching(request, scope).OrderedBy(db, sort ?? request.Sort));

    private static string Predicate(string sql) => sql[sql.IndexOf("WHERE", StringComparison.Ordinal)..];

    [Test]
    public async Task Should_EscapeTheWildcardsAndUseTheEscapeCharacter_When_ATextContainsPercentAndUnderscore()
    {
        var sql = await Sql(Query("100%_done"), ProjectScope());

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("100\\%\\_done"));
            Assert.That(sql, Does.Contain("ESCAPE '\\'"));
        });
    }

    [Test]
    public async Task Should_NeverTouchTheSearchVector_When_ATextIsGiven()
    {
        var sql = await Sql(Query("refun"), ProjectScope());

        Assert.That(Predicate(sql), Does.Not.Contain("search_vector"));
    }

    [Test]
    public async Task Should_LowerBothColumns_When_ATextIsGiven()
    {
        var sql = await Sql(Query("Refund"), ProjectScope());

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("lower(t.title) LIKE"));
            Assert.That(sql, Does.Contain("lower(COALESCE(t.description, '')) LIKE"));
        });
    }

    [Test]
    public async Task Should_LookTheKeyUpExactly_When_TheTextIsACaseKey()
    {
        var sql = await Sql(Query("TC-7"), ProjectScope());

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("t.key_seq = @keySeq").And.Contain("@keySeq='7'"));
            Assert.That(sql, Does.Not.Contain("LIKE"));
        });
    }

    [Test]
    public async Task Should_OrderByTheSequenceNotTheTextKey_When_NoSortIsGiven()
    {
        var sql = await Sql(Query(), ProjectScope());

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("ORDER BY t.key_seq, t.id"));
            Assert.That(sql, Does.Not.Contain("ORDER BY t.key,"));
        });
    }

    [Test]
    public async Task Should_EndEveryOrderInTheSequenceAndId_When_ATitleSortIsGiven()
    {
        var sql = await Sql(Query(sort: "title,desc"), ProjectScope());

        Assert.That(sql, Does.Contain("ORDER BY t.title DESC, t.key_seq, t.id"));
    }

    [Test]
    public async Task Should_FallBackToTheDefaultOrder_When_TheSortFieldIsUnknown()
    {
        var sql = await Sql(Query(sort: "nonsense,desc"), ProjectScope());

        Assert.That(sql, Does.Contain("ORDER BY t.key_seq, t.id"));
    }

    [Test]
    public async Task Should_RankByDeclaredOrder_When_APrioritySortIsGiven()
    {
        var sql = await Sql(Query(sort: "priority,asc"), ProjectScope());

        Assert.That(sql, Does.Contain("WHEN t.priority = 'CRITICAL' THEN 0"));
    }

    [Test]
    public async Task Should_OrderBySuiteNameThroughASubquery_When_ASuiteNameSortIsGiven()
    {
        var sql = await Sql(Query(sort: "suiteName"), ProjectScope());

        Assert.That(sql, Does.Contain("FROM suite"));
    }

    [Test]
    public async Task Should_RequireEveryTag_When_SeveralTagsAreGiven()
    {
        var sql = await Sql(Query(tags: ["smoke", "slow"]), ProjectScope());

        Assert.That(System.Text.RegularExpressions.Regex.Matches(sql, "FROM case_tag").Count, Is.EqualTo(2), "one membership test per tag, ANDed");
    }

    [Test]
    public async Task Should_MatchNothing_When_AReleaseVersionIsGiven()
    {
        var sql = await Sql(Query(releaseVersion: "4.3.0"), ProjectScope());

        Assert.That(Predicate(sql), Does.StartWith("WHERE FALSE"));
    }

    [Test]
    public async Task Should_ReadTheFlagsOfEverySignalAsked_When_HealthSignalsAreGiven()
    {
        var sql = await Sql(Query(health: [HealthSignal.UNLINKED, HealthSignal.ORPHANED]), ProjectScope());

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("c.unlinked"));
            Assert.That(sql, Does.Contain("c.orphaned"));
        });
    }

    [Test]
    public async Task Should_KeepFiledAndUnfiled_When_NoSuiteIsNamed()
    {
        var sql = await Sql(Query(), ProjectScope(Guid.Parse("0193f000-0000-7000-8000-00000000e001")));

        Assert.That(sql, Does.Contain("t.suite_id IS NULL"));
    }

    [Test]
    public async Task Should_AnswerUnfiledOnly_When_TheLiveSuitesAreEmpty()
    {
        var sql = await Sql(Query(), ProjectScope());

        Assert.That(Predicate(sql), Does.Contain("t.suite_id IS NULL").And.Not.Contain("IN ("));
    }

    [Test]
    public async Task Should_AddNoSuitePredicate_When_TheScopeIsNotBoundByTheTree()
    {
        var sql = await Sql(Query("refund"), CaseScope.AcrossProjects([Project]));

        Assert.That(Predicate(sql), Does.Not.Contain("suite_id"));
    }

    [Test]
    public async Task Should_MatchNothing_When_AClassificationFilterNamedNothingLive()
    {
        var scope = new CaseScope([Project], null, [], true, true, [], null, null);

        var sql = await Sql(Query(), scope);

        Assert.That(Predicate(sql), Does.StartWith("WHERE FALSE"));
    }
}
