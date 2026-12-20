using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Ports the Java <c>ReportingReadsAndNeverWritesTest</c> (plan 031 D6): <c>Tcms.Reporting</c> reads <c>tracker</c>'s
/// <c>issue_fact</c> and <c>release</c> in one file and writes neither. The crossing is SQL text, which no reference rule can
/// see. Comments are stripped first. The rule is about those two tables alone: reporting writes <c>case_health</c> and
/// <c>case_flake</c> by design.
/// </summary>
[TestFixture]
public sealed partial class ReportingReadsAndNeverWritesTests
{
    private const string TheCrossing = "DeliveryFacts.cs";

    private static readonly string Corpus = Path.Combine(
        ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory), "src", "Tcms.Reporting");

    [Test]
    public void Should_ReadTheWholeModule_When_TheRuleCollectsItsFiles() =>
        Assert.Multiple(() =>
        {
            Assert.That(SourceFiles().Count(), Is.GreaterThan(20), "the layout has moved and the rule would pass over nothing");
            Assert.That(SourceFiles().Select(Path.GetFileName), Does.Contain(TheCrossing));
        });

    [Test]
    public void Should_WriteNeitherTrackerTable_When_TheModuleIsRead()
    {
        var writers = SourceFiles()
            .Where(path => Write().IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path));

        Assert.That(writers, Is.Empty, "tracker is the one writer of issue_fact and release");
    }

    [Test]
    public void Should_NameTheTrackerTablesInOneFile_When_TheModuleIsRead()
    {
        var namers = SourceFiles()
            .Where(path => NamesATrackerTable(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path));

        Assert.That(namers, Is.EqualTo(new[] { TheCrossing }), "move the query into DeliveryFacts");
    }

    [TestCase("INSERT INTO issue_fact (issue_id) VALUES (1)")]
    [TestCase("update release SET status = 'RELEASED'")]
    [TestCase("DELETE FROM\n    issue_fact")]
    [TestCase("MERGE INTO release r USING x ON true")]
    [TestCase("TRUNCATE TABLE issue_fact")]
    public void Should_SeeAWrite_When_AStatementWritesATrackerTable(string sql) =>
        Assert.That(Write().IsMatch(sql), Is.True);

    [TestCase("SELECT 1 FROM issue_fact f")]
    [TestCase("INSERT INTO case_health (case_id) VALUES (1)")]
    [TestCase("UPDATE release_note SET body = ''")]
    [TestCase("// UPDATE release")]
    [TestCase("/* INSERT INTO\n issue_fact */")]
    public void Should_SeeNoWrite_When_NothingWritesATrackerTable(string source) =>
        Assert.That(Write().IsMatch(WithoutComments(source)), Is.False);

    [TestCase("SELECT 1\n  FROM release r", true)]
    [TestCase("LEFT JOIN issue_fact f ON true", true)]
    [TestCase("var sentence = \"No issue targets this release yet.\";", false)]
    [TestCase("SELECT f.release_id, f.release_assigned_at FROM execution_fact f", false)]
    [TestCase("/// <summary>Reads FROM release.</summary>", false)]
    public void Should_TellATableFromAWord_When_LookingForTheCrossing(string source, bool named) =>
        Assert.That(NamesATrackerTable(WithoutComments(source)), Is.EqualTo(named));

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(Corpus, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Corpus, path).Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin"));

    private static string WithoutComments(string source) => Comment().Replace(source, " ");

    private static bool NamesATrackerTable(string source) =>
        source.Contains("issue_fact", StringComparison.OrdinalIgnoreCase) || ReleaseTable().IsMatch(source);

    [GeneratedRegex(
        @"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|TRUNCATE(\s+TABLE)?)\s+(ONLY\s+)?(public\.)?(issue_fact|release)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Write();

    // "release" is a column prefix and an English word: it is the table only where SQL names a table.
    [GeneratedRegex(@"\b(FROM|JOIN|INTO|UPDATE|TABLE)\s+(public\.)?release\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseTable();

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
