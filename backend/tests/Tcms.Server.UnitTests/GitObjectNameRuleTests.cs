using System.Text.RegularExpressions;

namespace Tcms.Server.UnitTests;

/// <summary>
/// One answer to "what is a commit id", declared in two modules that may not reference each other, and checked rather than shared
/// (plan 029 D8). Ported from <c>backend/src/test/java/com/tcms/config/GitObjectNameRuleTest.java</c>. A property of the source
/// text, so no host and no database: <c>[0-9a-f]</c> under <c>IgnoreCase</c> accepts the same strings and is not the same rule to
/// whoever edits one of them.
/// </summary>
[TestFixture]
public sealed partial class GitObjectNameRuleTests
{
    private const string ExpectedPattern = "[0-9a-fA-F]{7,40}";

    private static DirectoryInfo Src => new(Path.Combine(CommittedSettings.Root().FullName, "src"));

    [Test]
    public void Should_SpellTheSameRule_When_ASurfaceValidatesACommitId()
    {
        var declared = Declarations().ToList();

        Assert.That(declared, Is.Not.Empty, "a check over no declaration passes for the wrong reason");
        Assert.That(declared.Select(found => found.Pattern), Is.All.EqualTo(ExpectedPattern), string.Join(", ", declared));
    }

    [Test]
    public void Should_BeDeclaredByTheTwoKnownValidatorsAlone_When_TheSourceIsRead()
    {
        var files = Declarations().Select(found => found.File);

        Assert.That(files, Is.EquivalentTo(new[] { "ExternalLinkService.cs", "RunEdit.cs" }), "a third surface validating a commit id is a decision");
    }

    [TestCase("4f9c2b1", true, TestName = "Should_AcceptSevenCharacters_When_PastedFromATerminal")]
    [TestCase("4f9c2b1e8a7d6c5b4a39281706f5e4d3c2b1a098", true, TestName = "Should_AcceptAFullSha1_When_ItIsForty")]
    [TestCase("4f9c2b", false, TestName = "Should_RefuseSixCharacters_When_BelowTheBound")]
    [TestCase("release/4.3", false, TestName = "Should_RefuseABranchName_When_ItIsNotAnObjectName")]
    [TestCase("4f9c2b1e8a7d6c5b4a39281706f5e4d3c2b1a0984f9c2b1e8a7d6c5b4a392817", false, TestName = "Should_RefuseASha256_When_ItIsSixtyFour")]
    public void TheRule(string value, bool accepted) =>
        Assert.That(Regex.IsMatch(value, $@"^{ExpectedPattern}\z", RegexOptions.CultureInvariant), Is.EqualTo(accepted));

    private static IEnumerable<(string File, string Pattern)> Declarations() =>
        Src.EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(Src.FullName, file.FullName).Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj"))
            .SelectMany(file => Declaration().Matches(File.ReadAllText(file.FullName))
                .Select(match => (file.Name, match.Groups[1].Value)));

    /// <summary>The one form both declarations take: a generated regex named <c>GitObjectName</c>, anchored at both ends.</summary>
    [GeneratedRegex("""\[GeneratedRegex\(@"\^(.*?)\\z"[^\]]*\)\]\s*private static partial Regex GitObjectName\(\);""", RegexOptions.CultureInvariant)]
    private static partial Regex Declaration();
}
