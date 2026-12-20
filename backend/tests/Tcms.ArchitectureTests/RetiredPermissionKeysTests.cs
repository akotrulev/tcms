using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Plan 034 §2 and spec E15: no source file under <c>src/</c> names a permission key or a project role that V16 retired. A
/// check on a retired key does not refuse, it throws and answers 500, and only when somebody calls it, so this reads the source.
/// </summary>
/// <remarks>
/// A struck-through span (<c>~~Test Lead~~ → Manager</c>) records what was replaced and is not read. In a generated file and in a
/// scaffolded entity only the code is read: their comments are copies of the contract's prose and of the database's column
/// comments, and are corrected there.
/// </remarks>
[TestFixture]
public sealed partial class RetiredPermissionKeysTests
{
    private const string Scaffolded = "Scaffolded by tools/scaffold.sh";

    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    [Test]
    public void Should_FindTheSource_When_TheRuleReadsIt() =>
        Assert.That(SourceFiles().Count(), Is.GreaterThan(200), "the layout has moved and the rule would pass over nothing");

    [Test]
    public void Should_NameNoRetiredKeyOrRole_When_TheSourceIsRead()
    {
        var hits = SourceFiles()
            .SelectMany(path => Retired()
                .Matches(Read(path, File.ReadAllText(path)))
                .Select(hit => $"{Path.GetRelativePath(Root, path)}: {hit.Value}"))
            .Distinct();

        Assert.That(hits, Is.Empty);
    }

    [TestCase("""RequirePermission("case:edit")""")]
    [TestCase("""private const string Read = "staffing:read";""")]
    [TestCase("""return "needs library:manage for the Background";""")]
    [TestCase("/// <summary>Gated on <c>workitem:manage</c>.</summary>")]
    [TestCase("""var role = "Viewer";""")]
    [TestCase("""var sentence = "Ask a test lead.";""")]
    [TestCase("Role.TestEngineerId")]
    [TestCase("// a Project Manager reads it")]
    public void Should_SeeAName_When_ARetiredKeyOrRoleIsWritten(string source) =>
        Assert.That(Retired().IsMatch(Read("a.cs", source)), Is.True);

    [TestCase("""RequirePermission("project:contribute")""")]
    [TestCase("""var keys = new[] { "case:create", "time:approve", "release:cut", "test_case:read" };""")]
    [TestCase("// each viewer's own preview, and the latest lead time")]
    [TestCase("/// ~~Test Lead~~ → Manager")]
    [TestCase("/// ~~<c>suite:manage</c>, Test Engineer\n/// and above~~ → one key.")]
    public void Should_SeeNoName_When_ItIsCurrentOrStruckThrough(string source) =>
        Assert.That(Retired().IsMatch(Read("a.cs", source)), Is.False);

    [TestCase("a.g.cs", "/// <c>case:approve</c>\nint x;", false)]
    [TestCase("Role.cs", "// Scaffolded by tools/scaffold.sh.\n/// Viewer\nint x;", false)]
    [TestCase("a.g.cs", """var key = "case:approve";""", true)]
    [TestCase("Role.cs", "// Scaffolded by tools/scaffold.sh.\nvar name = \"Viewer\";", true)]
    public void Should_ReadOnlyTheCode_When_TheFileIsGeneratedOrScaffolded(string file, string source, bool named) =>
        Assert.That(Retired().IsMatch(Read(file, source)), Is.EqualTo(named));

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Root, path).Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin"));

    private static string Read(string path, string source)
    {
        var copied = path.EndsWith(".g.cs", StringComparison.Ordinal) || source.Contains(Scaffolded, StringComparison.Ordinal);
        var live = copied ? CommentLine().Replace(source, string.Empty) : source;
        return StruckThrough().Replace(live, " ");
    }

    [GeneratedRegex(
        @"(?<![\w:])(case:(read|edit|delete|comment|review|approve)|issue:(read|create|edit|comment|delete|import|workflow)"
        + @"|board:(read|rank|configure)|run:(create|execute|close)|evidence:(attach|delete)|result:amend|defect:create"
        + @"|suite:(manage|delete|review|approve)|library:manage|plan:(create|edit|delete|review|approve)|report:(view|export)"
        + @"|doc:(read|edit|review|publish)|artifact:(read|edit|delete)|release:(read|manage|publish)|integration:manage"
        + @"|time:(read|edit)|staffing:(read|allocate)|workitem:manage)(?![\w:])"
        + @"|\bViewer(Id)?\b|\bVIEWER\b|(?i:\b(test[ _]?(engineer|lead)|project[ _]?manager))",
        RegexOptions.CultureInvariant)]
    private static partial Regex Retired();

    [GeneratedRegex(@"~~.{0,300}?~~", RegexOptions.Singleline)]
    private static partial Regex StruckThrough();

    [GeneratedRegex(@"^[ \t]*//.*$", RegexOptions.Multiline)]
    private static partial Regex CommentLine();
}
