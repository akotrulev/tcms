namespace Tcms.ArchitectureTests;

/// <summary>
/// Ports the Java <c>ModuleStructureTest</c> (Spring Modulith's verification). A module is a project here, and its
/// <c>ProjectReference</c>s are its declared dependencies: the compiler refuses an undeclared import, so what is left to
/// check is the declarations themselves. Modulith's other half, "every module declares", has no subject: a project with
/// no reference has declared none, not an unrestricted set.
/// </summary>
[TestFixture]
public sealed class ModuleStructureTests
{
    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    [Test]
    public void Should_FindExactlyTheDeclaredModules_When_SrcIsRead()
    {
        var src = ProjectGraph.Read(Root, "src").Select(project => project.Name);

        Assert.That(
            src,
            Is.EquivalentTo(ModuleRules.Declarations.Keys.Append(ModuleRules.CompositionRoot)),
            "a module is added on purpose: give it a row in ModuleRules.Declarations, and read the foundation rule it is now under");
    }

    [Test]
    public void Should_ReferenceOnlyWhatItDeclares_When_AModuleIsBuilt() =>
        Assert.That(ModuleRules.UndeclaredReferences(ProjectGraph.Read(Root, "src")), Is.Empty);

    [Test]
    public void Should_DeclareOnlyFoundationModules_When_AModuleDeclaresAReference()
    {
        var illegal = ModuleRules.Declarations
            .SelectMany(row => row.Value.Where(target => !ModuleRules.FoundationModules.Contains(target)).Select(target => $"{row.Key} -> {target}"));

        Assert.That(illegal, Is.Empty, "every other edge crosses through the outbox; a sixth foundation module is a plan decision");
    }

    [Test]
    public void Should_ReferenceEveryModule_When_TheProjectIsTheCompositionRoot()
    {
        var server = ProjectGraph.Read(Root, "src").Single(project => project.Name == ModuleRules.CompositionRoot);

        Assert.That(
            server.References.Select(reference => Path.GetFileNameWithoutExtension(reference)),
            Is.EquivalentTo(ModuleRules.Declarations.Keys));
    }

    [Test]
    public void Should_FormNoCycle_When_TheProjectGraphIsRead() =>
        Assert.That(ModuleRules.Cycles(ProjectGraph.Read(Root, "src")), Is.Empty);

    [Test]
    public void Should_ReportTheCycle_When_TwoModulesReferenceEachOther()
    {
        var graph = new[]
        {
            new ProjectNode("src/Tcms.Identity/Tcms.Identity.csproj", ["src/Tcms.Project/Tcms.Project.csproj"]),
            new ProjectNode("src/Tcms.Project/Tcms.Project.csproj", ["src/Tcms.Identity/Tcms.Identity.csproj"]),
        };

        Assert.That(ModuleRules.Cycles(graph), Is.EqualTo(new[] { "Tcms.Identity -> Tcms.Project -> Tcms.Identity" }));
    }

    [Test]
    public void Should_ReportTheReference_When_AModuleReferencesWhatItDoesNotDeclare()
    {
        var project = new ProjectNode("src/Tcms.Project/Tcms.Project.csproj", ["src/Tcms.Identity/Tcms.Identity.csproj"]);

        Assert.That(
            ModuleRules.UndeclaredReferences([project]),
            Is.EqualTo(new[] { "src/Tcms.Project/Tcms.Project.csproj references Tcms.Identity, which its declaration does not name" }));
    }

    [Test]
    public void Should_ReportTheModule_When_ItHasNoDeclaration()
    {
        var project = new ProjectNode("src/Tcms.Unlisted/Tcms.Unlisted.csproj", ["src/Tcms.Tenancy/Tcms.Tenancy.csproj"]);

        Assert.That(
            ModuleRules.UndeclaredReferences([project]),
            Is.EqualTo(new[] { "src/Tcms.Unlisted/Tcms.Unlisted.csproj has no row in ModuleRules.Declarations" }));
    }
}
