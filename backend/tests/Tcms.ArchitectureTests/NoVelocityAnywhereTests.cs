using System.Text;
using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Ports the Java <c>NoVelocityAnywhereTest</c> (plan 030 D6): there is no sprint, so there is nothing a velocity would
/// be measured over, and no endpoint, field or type of the backend or the contract is named after one. Comments and the
/// contract's prose are stripped first, so a sentence saying the product has none is not a hit. If a cadence is ever
/// introduced, delete this rule in the commit that introduces it. The frontend's half is
/// <c>frontend/src/app/noVelocity.test.ts</c>.
/// </summary>
[TestFixture]
public sealed partial class NoVelocityAnywhereTests
{
    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    private static readonly string Contract = Path.GetFullPath(Path.Combine(Root, "..", "docs", "specs", "openapi.yaml"));

    [Test]
    public void Should_FindBothCorpora_When_TheRuleReadsThem() =>
        Assert.Multiple(() =>
        {
            Assert.That(SourceFiles().Count(), Is.GreaterThan(200), "the layout has moved and the rule would pass over nothing");
            Assert.That(File.ReadAllText(Contract), Does.Contain("openapi:"));
        });

    [Test]
    public void Should_NameNothingAfterAVelocity_When_TheBackendAndTheContractAreRead()
    {
        var hits = SourceFiles()
            .Where(path => Velocity().IsMatch(WithoutComments(File.ReadAllText(path))))
            .Select(path => Path.GetRelativePath(Root, path))
            .ToList();

        if (Velocity().IsMatch(WithoutDescriptions(File.ReadAllText(Contract))))
        {
            hits.Add(Contract);
        }

        Assert.That(hits, Is.Empty);
    }

    [TestCase("public int Velocity { get; }")]
    [TestCase("var teamVELOCITY = 0; // the sum")]
    public void Should_SeeAName_When_CodeIsNamedAfterAVelocity(string code) =>
        Assert.That(Velocity().IsMatch(WithoutComments(code)), Is.True);

    [TestCase("int x; // no velocity")]
    [TestCase("/// <summary>There is no velocity.</summary>\nint x;")]
    [TestCase("/* no\n velocity */ int x;")]
    public void Should_IgnoreTheWord_When_ItSitsInAComment(string code) =>
        Assert.That(Velocity().IsMatch(WithoutComments(code)), Is.False);

    [TestCase("  /velocity:\n    get: {}")]
    [TestCase("  description: |\n    prose\n  velocity: 1")]
    public void Should_SeeAName_When_TheContractDeclaresAVelocity(string yaml) =>
        Assert.That(Velocity().IsMatch(WithoutDescriptions(yaml)), Is.True);

    [TestCase("# no velocity")]
    [TestCase("  description: no velocity")]
    [TestCase("  summary: no velocity")]
    [TestCase("  description: |\n    There is no\n\n    velocity.")]
    [TestCase("- name: Flow\n  x-note: no velocity")]
    public void Should_IgnoreTheWord_When_ItSitsInTheContractsProse(string yaml) =>
        Assert.That(Velocity().IsMatch(WithoutDescriptions(yaml)), Is.False);

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Root, path).Split(Path.DirectorySeparatorChar).Any(segment => segment is "obj" or "bin"));

    private static string WithoutComments(string source) => Comment().Replace(source, " ");

    /// <summary>
    /// The contract without its prose, line by line as the Java strips it: a <c>description:</c>, <c>summary:</c> or
    /// comment line goes, and after a block scalar or a <c>- name:</c> so does everything indented further.
    /// </summary>
    private static string WithoutDescriptions(string yaml)
    {
        var kept = new StringBuilder();
        var blockIndent = -1;
        foreach (var line in yaml.Split('\n'))
        {
            var trimmed = line.Trim();
            var indent = line.Length - line.TrimStart().Length;

            if (blockIndent >= 0)
            {
                if (trimmed.Length == 0 || indent > blockIndent)
                {
                    continue;
                }

                blockIndent = -1;
            }

            if (ProseStarts.Any(start => trimmed.StartsWith(start, StringComparison.Ordinal)))
            {
                if (trimmed.EndsWith('|') || trimmed.EndsWith('>') || trimmed.StartsWith("- name:", StringComparison.Ordinal))
                {
                    blockIndent = indent;
                }

                continue;
            }

            kept.Append(line).Append('\n');
        }

        return kept.ToString();
    }

    private static readonly string[] ProseStarts = ["description:", "summary:", "- name:", "#"];

    [GeneratedRegex("velocity", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Velocity();

    [GeneratedRegex(@"/\*.*?\*/|//[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
