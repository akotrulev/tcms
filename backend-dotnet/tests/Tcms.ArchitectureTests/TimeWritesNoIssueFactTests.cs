using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Ports the Java <c>TimeWritesNoIssueFactTest</c> (plan 032 D6): <c>Tcms.Time</c> reads <c>tracker</c>'s <c>issue_fact</c> in one
/// file and never writes it. The projection has one writer, and a second one would leave two figures that disagree with no error.
/// The crossing is SQL text, which no reference rule can see. Comments are stripped first.
/// </summary>
[TestFixture]
public sealed partial class TimeWritesNoIssueFactTests
{
    private const string TheCrossing = "IssueFacts.cs";

    private static readonly string Corpus = Path.Combine(
        ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory), "src", "Tcms.Time");

    [Test]
    public void Should_ReadTheWholeModule_When_TheRuleCollectsItsFiles()
    {
        var files = SourceFiles().Select(Path.GetFileName).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(files, Has.Count.GreaterThan(15), "the layout has moved and the rule would pass over nothing");
            Assert.That(files, Does.Contain(TheCrossing));
        });
    }

    [Test]
    public void Should_WriteNoIssueFact_When_TheModuleIsRead()
    {
        var writers = SourceFiles()
            .Where(path => Write().IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path));

        Assert.That(writers, Is.Empty, "tracker is the one writer of issue_fact");
    }

    [Test]
    public void Should_NameTheProjectionInOneFile_When_TheModuleIsRead()
    {
        var namers = SourceFiles()
            .Where(path => Named().IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path));

        Assert.That(namers, Is.EqualTo(new[] { TheCrossing }), "move the query into IssueFacts");
    }

    [TestCase("INSERT INTO issue_fact (issue_id) VALUES (1)")]
    [TestCase("update issue_fact SET title = ''")]
    [TestCase("DELETE FROM\n    issue_fact")]
    [TestCase("MERGE INTO issue_fact f USING x ON true")]
    [TestCase("TRUNCATE TABLE issue_fact")]
    public void Should_SeeAWrite_When_AStatementWritesTheProjection(string sql) =>
        Assert.That(Write().IsMatch(sql), Is.True);

    [TestCase("SELECT 1 FROM issue_fact f")]
    [TestCase("UPDATE issue_time_rollup SET approved_hours = 0")]
    [TestCase("// UPDATE issue_fact")]
    [TestCase("/* INSERT INTO\n issue_fact */")]
    public void Should_SeeNoWrite_When_NothingWritesTheProjection(string source) =>
        Assert.That(Write().IsMatch(WithoutComments(source)), Is.False);

    [TestCase("SELECT 1\n  FROM issue_fact f", true)]
    [TestCase("var column = \"issue_fact_id\";", false)]
    [TestCase("/// <summary>Reads issue_fact.</summary>", false)]
    public void Should_TellTheTableFromALongerName_When_LookingForTheCrossing(string source, bool named) =>
        Assert.That(Named().IsMatch(WithoutComments(source)), Is.EqualTo(named));

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(Corpus, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Corpus, path).Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin"));

    private static string WithoutComments(string source) => Comment().Replace(source, " ");

    [GeneratedRegex(
        @"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|TRUNCATE(\s+TABLE)?)\s+(ONLY\s+)?(public\.)?issue_fact\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Write();

    [GeneratedRegex(@"\bissue_fact\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Named();

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
