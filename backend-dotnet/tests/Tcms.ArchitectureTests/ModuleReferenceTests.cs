namespace Tcms.ArchitectureTests;

[TestFixture]
public sealed class ModuleReferenceTests
{
    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    [Test]
    public void Should_ReferenceOnlyFoundationModules_When_AProjectInSrcIsBuilt()
    {
        var src = ProjectGraph.Read(Root, "src");

        Assert.Multiple(() =>
        {
            Assert.That(src.Select(p => p.Name), Does.Contain(ModuleRules.CompositionRoot).And.Contain("Tcms.Http"));
            Assert.That(ModuleRules.Violations(src), Is.Empty);
        });
    }

    [Test]
    public void Should_ReportTheReference_When_AModuleReferencesAModuleOutsideTheFoundation()
    {
        var execution = new ProjectNode("src/Tcms.Execution/Tcms.Execution.csproj", ["src/Tcms.Reporting/Tcms.Reporting.csproj"]);

        Assert.That(
            ModuleRules.Violations([execution]),
            Is.EqualTo(new[] { "src/Tcms.Execution/Tcms.Execution.csproj references Tcms.Reporting, which is not a foundation module" }));
    }

    [Test]
    public void Should_AcceptTheReference_When_AModuleReferencesAFoundationModule()
    {
        var execution = new ProjectNode(
            "src/Tcms.Execution/Tcms.Execution.csproj",
            ["src/Tcms.Http/Tcms.Http.csproj", "src/Tcms.Tenancy/Tcms.Tenancy.csproj"]);

        Assert.That(ModuleRules.Violations([execution]), Is.Empty);
    }

    [Test]
    public void Should_AcceptAnyModule_When_TheCompositionRootReferencesIt()
    {
        var server = new ProjectNode("src/Tcms.Server/Tcms.Server.csproj", ["src/Tcms.Reporting/Tcms.Reporting.csproj"]);

        Assert.That(ModuleRules.Violations([server]), Is.Empty);
    }

    [TestCase("src/Tcms.Http/Tcms.Http.csproj")]
    [TestCase("src/Tcms.Server/Tcms.Server.csproj")]
    public void Should_ReportTheReference_When_AProjectInSrcReferencesTools(string project)
    {
        var node = new ProjectNode(project, ["tools/Tcms.ContractGen/Tcms.ContractGen.csproj"]);

        Assert.That(
            ModuleRules.Violations([node]),
            Is.EqualTo(new[] { $"{project} references tools/Tcms.ContractGen/Tcms.ContractGen.csproj, outside src/" }));
    }
}
