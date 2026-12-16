using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// Every identifier a schema comment names is one the migrated schema still has — the one part of the DDL
/// nothing else validates, since a model check compares columns, not sentences.
/// Ported from <c>backend/src/test/java/com/tcms/schema/SchemaCommentTest.java</c>.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SchemaCommentTests : DotnetOnlyTest
{
    /// <summary>Tokens that look like identifiers and are not, each with what it is.</summary>
    private static readonly IReadOnlyDictionary<string, string> NotASchemaIdentifier = new Dictionary<string, string>
    {
        ["pass_rate"] = "a metric name inside the exit-criteria JSON example, not an identifier",
        ["external_issue_key"] = "a column V75 argues must NOT exist; the comment names it to forbid it",
    };

    private IReadOnlyDictionary<string, string> comments = new Dictionary<string, string>();
    private IReadOnlyDictionary<string, IReadOnlySet<string>> columnsByTable = new Dictionary<string, IReadOnlySet<string>>();
    private IReadOnlySet<string> identifiers = new HashSet<string>();

    [OneTimeSetUp]
    public async Task ReadTheCatalogue()
    {
        var catalog = new CatalogProbe(Connections);
        comments = await catalog.CommentsAsync(Cancellation);
        columnsByTable = await catalog.ColumnsByTableAsync(Cancellation);
        identifiers = await catalog.IdentifiersAsync(Cancellation);
    }

    [Test]
    public void Should_NameALiveColumn_When_ACommentWritesTableDotColumn()
    {
        var scan = SchemaCommentScan.QualifiedReferences(comments, columnsByTable);

        Assert.Multiple(() =>
        {
            Assert.That(scan.Unresolved, Is.Empty,
                "comments naming a column the table does not have: stale, or a shorthand for a column with a real name");
            Assert.That(scan.Resolved, Is.GreaterThanOrEqualTo(15), "qualified references resolved; the rule is asleep at zero");
        });
    }

    [Test]
    public void Should_NameADeclaredObject_When_ACommentWritesASnakeCaseToken()
    {
        var tokens = SchemaCommentScan.BareTokens(comments);

        var unknown = tokens
            .Where(token => !identifiers.Contains(token.Token) && !NotASchemaIdentifier.ContainsKey(token.Token))
            .Select(token => $"{token.Comment}: {token.Token}")
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(unknown, Is.Empty,
                "comments naming something shaped like an identifier that is not one: a dropped table, a renamed index");
            Assert.That(tokens, Has.Count.GreaterThanOrEqualTo(100), "snake_case tokens scanned; the rule is asleep at zero");
        });
    }

    [Test]
    public void Should_StillExcuseAToken_When_AnExemptionIsListed()
    {
        var present = SchemaCommentScan.BareTokens(comments).Select(token => token.Token).ToHashSet(StringComparer.Ordinal);

        var dead = NotASchemaIdentifier.Keys.Where(token => !present.Contains(token)).ToList();
        var shadowed = NotASchemaIdentifier.Keys.Where(identifiers.Contains).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(dead, Is.Empty, "exemptions that excuse nothing: no comment contains the token any more");
            Assert.That(shadowed, Is.Empty, "exemptions for tokens the database declares would outlive the object");
        });
    }

    [Test]
    public void Should_ReadEveryComment_When_TheCorpusIsLoaded()
    {
        Assert.Multiple(() =>
        {
            Assert.That(comments, Has.Count.GreaterThanOrEqualTo(150), "an empty or truncated corpus is a green suite that checks nothing");
            Assert.That(comments.Keys, Does.Contain("table suite_condition").And.Contain("table role_assignment"),
                "the two comments V49 repaired must be in the corpus");
        });
    }
}
