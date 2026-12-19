using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Ports the Java <c>BillingReadsAndNeverWritesTest</c> (plan 032 D6): <c>Tcms.Billing</c> reads <c>time</c>'s tables and the
/// tracker's issue projection, each in one file, writes none of them, and reads <c>issue_time_rollup</c> nowhere: an invoice needs
/// the entries, not their sum. The crossing is SQL text, which no reference rule can see. Comments are stripped first, and a table
/// is matched on word boundaries: <c>invoice_line_entry.time_entry_id</c> is this module's own column.
/// </summary>
[TestFixture]
public sealed partial class BillingReadsAndNeverWritesTests
{
    private const string Hours = "ApprovedTimeFacts.cs";
    private const string Subjects = "IssueSubjectFacts.cs";

    private static readonly string Corpus = Path.Combine(
        ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory), "src", "Tcms.Billing");

    [Test]
    public void Should_ReadTheWholeModule_When_TheRuleCollectsItsFiles()
    {
        var files = SourceFiles().Select(Path.GetFileName).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(files, Has.Count.GreaterThan(20), "the layout has moved and the rule would pass over nothing");
            Assert.That(files, Does.Contain(Hours).And.Contain(Subjects));
        });
    }

    [Test]
    public void Should_WriteNoForeignTable_When_TheModuleIsRead()
    {
        var writers = SourceFiles()
            .Where(path => Write().IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path));

        Assert.That(writers, Is.Empty, "time and the tracker are the writers of their tables");
    }

    [TestCase("time_entry", Hours)]
    [TestCase("timesheet_period", Hours)]
    [TestCase("issue_fact", Subjects)]
    public void Should_NameTheTableInItsOwnerAlone_When_TheModuleIsRead(string table, string owner) =>
        Assert.That(Namers(table), Is.EqualTo(new[] { owner }), $"move the query into {owner}");

    [Test]
    public void Should_NameTheRollupNowhere_When_TheModuleIsRead() =>
        Assert.That(Namers("issue_time_rollup"), Is.Empty, "an invoice needs the entries, not their sum");

    [TestCase("INSERT INTO time_entry (id) VALUES (1)")]
    [TestCase("update timesheet_period SET state = 'OPEN'")]
    [TestCase("DELETE FROM\n    issue_fact")]
    [TestCase("MERGE INTO issue_time_rollup r USING x ON true")]
    [TestCase("TRUNCATE TABLE time_entry")]
    public void Should_SeeAWrite_When_AStatementWritesAForeignTable(string sql) =>
        Assert.That(Write().IsMatch(sql), Is.True);

    [TestCase("SELECT 1 FROM time_entry e JOIN timesheet_period p ON p.id = e.period_id")]
    [TestCase("UPDATE rate_card SET currency = 'EUR'")]
    [TestCase("// UPDATE time_entry")]
    [TestCase("/* INSERT INTO\n issue_fact */")]
    public void Should_SeeNoWrite_When_NothingWritesAForeignTable(string source) =>
        Assert.That(Write().IsMatch(WithoutComments(source)), Is.False);

    [TestCase("SELECT 1\n  FROM time_entry e", true)]
    [TestCase("var column = \"time_entry_id\";", false)]
    [TestCase("/// <summary>Reads time_entry.</summary>", false)]
    public void Should_TellTheTableFromALongerName_When_LookingForTheCrossing(string source, bool named) =>
        Assert.That(Named("time_entry").IsMatch(WithoutComments(source)), Is.EqualTo(named));

    private static List<string?> Namers(string table) =>
        [.. SourceFiles()
            .Where(path => Named(table).IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path))];

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(Corpus, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Corpus, path).Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin"));

    private static string WithoutComments(string source) => Comment().Replace(source, " ");

    private static Regex Named(string table) =>
        new($@"\b{Regex.Escape(table)}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [GeneratedRegex(
        @"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|TRUNCATE(\s+TABLE)?)\s+(ONLY\s+)?(public\.)?(time_entry|timesheet_period|issue_fact|issue_time_rollup)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Write();

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
