using System.Xml.Linq;

namespace Tcms.ArchitectureTests;

/// <summary>
/// Plan 025 D16: EF Core's design-time package lives in tools/Tcms.Scaffold only. In src/ it would ship
/// the scaffolder, Roslyn and Humanizer in the server image.
/// </summary>
[TestFixture]
public sealed class DesignTimePackageTests
{
    private const string DesignPackage = "Microsoft.EntityFrameworkCore.Design";

    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    [Test]
    public void Should_ReferenceNoDesignTimePackage_When_AProjectInSrcIsBuilt()
    {
        var offenders = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(path => XDocument.Load(path).Descendants("PackageReference")
                .Any(reference => string.Equals((string?)reference.Attribute("Include"), DesignPackage, StringComparison.OrdinalIgnoreCase)))
            .Select(path => Path.GetRelativePath(Root, path));

        Assert.That(offenders, Is.Empty);
    }

    [Test]
    public void Should_ReferenceTheDesignTimePackage_When_TheProjectIsTheScaffolder()
    {
        var scaffold = XDocument.Load(Path.Combine(Root, "tools", "Tcms.Scaffold", "Tcms.Scaffold.csproj"));

        Assert.That(
            scaffold.Descendants("PackageReference").Select(reference => (string?)reference.Attribute("Include")),
            Does.Contain(DesignPackage));
    }
}
