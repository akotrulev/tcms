using System.Text.RegularExpressions;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Ports the intent of the Java <c>ArchitectureRulesTest</c>. Its rules about dependency edges between packages become
/// rules about project references and namespaces. Two rules are held elsewhere: the wall clock is banned in
/// <c>BannedSymbols.txt</c> (<c>DateTime.UtcNow</c> and friends; inject <c>TimeProvider</c>), and "every event handler
/// takes a company-scoped event" is the signature of <c>IOutboxHandler&lt;TEvent&gt;.HandleAsync</c>, whose
/// <c>OutboxMessage</c> carries the company. The rest are Java-specific, or wait for the module they are about. The
/// port ledger's row for the Java class lists each one.
/// </summary>
[TestFixture]
public sealed partial class ArchitectureRulesTests
{
    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    /// <summary>
    /// What the Java checked as "tenancy depends on nothing", "storage depends on tenancy alone" and "api depends on
    /// NOTHING": the foundation's own edges, exactly. Widening one is legal under every other rule, so it is pinned here.
    /// </summary>
    [TestCase("Tcms.Http", new string[0])]
    [TestCase("Tcms.Tenancy", new[] { "Tcms.Http" })]
    [TestCase("Tcms.Storage", new[] { "Tcms.Http", "Tcms.Tenancy" })]
    [TestCase("Tcms.Project", new[] { "Tcms.Http", "Tcms.Tenancy" })]
    [TestCase("Tcms.Identity", new[] { "Tcms.Http", "Tcms.Tenancy", "Tcms.Project", "Tcms.Storage" })]
    public void Should_ReferenceExactlyItsDeclaration_When_TheModuleIsFoundation(string module, string[] references)
    {
        var project = ProjectGraph.Read(Root, "src").Single(node => node.Name == module);

        Assert.That(project.References.Select(reference => Path.GetFileNameWithoutExtension(reference)), Is.EquivalentTo(references));
    }

    [TestCaseSource(typeof(ModuleRules), nameof(ModuleRules.Leaves))]
    public void Should_BeReferencedOnlyByTheCompositionRoot_When_TheModuleIsALeaf(string leaf)
    {
        var referrers = ProjectGraph.Read(Root, "src")
            .Where(project => project.Name != ModuleRules.CompositionRoot)
            .Where(project => project.References.Any(reference => Path.GetFileNameWithoutExtension(reference) == leaf))
            .Select(project => project.Name);

        Assert.That(referrers, Is.Empty);
    }

    /// <summary>
    /// The Java took a type's module from its package, and a rule over packages saw every edge. Here the project is the
    /// module, so a type's namespace has to name its project, or a reader (and a namespace rule) is told the wrong module.
    /// </summary>
    [Test]
    public void Should_DeclareANamespaceUnderItsProject_When_AFileIsInSrc()
    {
        var offenders = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Where(path => !path.Split('/').Any(segment => segment is "obj" or "bin"))
            .Where(path => path != "src/Tcms.Server/Program.cs")
            .Where(path => !NamespaceIsUnderProject(path, File.ReadAllText(Path.Combine(Root, path))));

        Assert.That(offenders, Is.Empty);
    }

    [TestCase("src/Tcms.Identity/Persistence/AppUser.cs", "namespace Tcms.Identity.Persistence;", true)]
    [TestCase("src/Tcms.Identity/IdentityServiceCollectionExtensions.cs", "namespace Tcms.Identity;", true)]
    [TestCase("src/Tcms.Identity/Roles.cs", "namespace Tcms.Project;", false)]
    [TestCase("src/Tcms.Identity/Roles.cs", "namespace Tcms.IdentityExtras;", false)]
    [TestCase("src/Tcms.Identity/Roles.cs", "public sealed class Roles;", false)]
    public void Should_JudgeTheNamespace_When_AFileDeclaresOne(string path, string text, bool underProject) =>
        Assert.That(NamespaceIsUnderProject(path, text), Is.EqualTo(underProject));

    private static bool NamespaceIsUnderProject(string path, string text)
    {
        var project = path.Split('/')[1];
        var namespaces = Namespace().Matches(text).Select(match => match.Groups["name"].Value).ToList();
        return namespaces.Count > 0
            && namespaces.All(name => name == project || name.StartsWith(project + ".", StringComparison.Ordinal));
    }

    [GeneratedRegex(@"^\s*namespace\s+(?<name>[\w.]+)", RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex Namespace();
}
