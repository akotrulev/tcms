using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Ports the Java <c>StaffingReadsNoTimeEntryTest</c> (plan 032 D6): <c>Tcms.Staffing</c> reads <c>time</c>'s tables in one file and
/// never writes them. Two writers of the same hours would leave a utilisation figure that stops matching its timesheet with no
/// error. The crossing is SQL text, which no reference rule can see. Comments are stripped first.
/// </summary>
[TestFixture]
public sealed partial class StaffingReadsNoTimeEntryTests
{
    private const string TheCrossing = "TimeFacts.cs";

    private static readonly string Corpus = Path.Combine(
        ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory), "src", "Tcms.Staffing");

    [Test]
    public void Should_ReadTheWholeModule_When_TheRuleCollectsItsFiles()
    {
        var files = SourceFiles().Select(Path.GetFileName).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(files, Has.Count.GreaterThan(20), "the layout has moved and the rule would pass over nothing");
            Assert.That(files, Does.Contain(TheCrossing));
        });
    }

    [Test]
    public void Should_WriteNoTimeTable_When_TheModuleIsRead()
    {
        var writers = SourceFiles()
            .Where(path => Write().IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path));

        Assert.That(writers, Is.Empty, "time is the one writer of its tables");
    }

    [Test]
    public void Should_NameTimesTablesInOneFile_When_TheModuleIsRead()
    {
        var namers = SourceFiles()
            .Where(path => Named().IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetFileName(path));

        Assert.That(namers, Is.EqualTo(new[] { TheCrossing }), "move the query into TimeFacts");
    }

    [TestCase("INSERT INTO time_entry (id) VALUES (1)")]
    [TestCase("update timesheet_period SET state = 'OPEN'")]
    [TestCase("DELETE FROM\n    time_entry")]
    [TestCase("MERGE INTO time_entry e USING x ON true")]
    [TestCase("TRUNCATE TABLE timesheet_period")]
    public void Should_SeeAWrite_When_AStatementWritesATimeTable(string sql) =>
        Assert.That(Write().IsMatch(sql), Is.True);

    [TestCase("SELECT 1 FROM time_entry e JOIN timesheet_period p ON p.id = e.period_id")]
    [TestCase("UPDATE allocation SET percent = 1")]
    [TestCase("// UPDATE time_entry")]
    [TestCase("/* INSERT INTO\n timesheet_period */")]
    public void Should_SeeNoWrite_When_NothingWritesATimeTable(string source) =>
        Assert.That(Write().IsMatch(WithoutComments(source)), Is.False);

    [TestCase("SELECT 1\n  FROM time_entry e", true)]
    [TestCase("join timesheet_period p", true)]
    [TestCase("var column = \"time_entry_id\";", false)]
    [TestCase("/// <summary>Reads time_entry.</summary>", false)]
    public void Should_TellTheTableFromALongerName_When_LookingForTheCrossing(string source, bool named) =>
        Assert.That(Named().IsMatch(WithoutComments(source)), Is.EqualTo(named));

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(Corpus, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Corpus, path).Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin"));

    private static string WithoutComments(string source) => Comment().Replace(source, " ");

    [GeneratedRegex(
        @"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|TRUNCATE(\s+TABLE)?)\s+(ONLY\s+)?(public\.)?(time_entry|timesheet_period)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Write();

    [GeneratedRegex(@"\b(time_entry|timesheet_period)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Named();

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
