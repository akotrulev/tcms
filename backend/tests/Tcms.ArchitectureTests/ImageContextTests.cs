using System.Xml.Linq;

namespace Tcms.ArchitectureTests;

/// <summary>
/// The image's build context leaves every Markdown file under backend/ out, so one that a project embeds has to be
/// re-admitted by name, or `dotnet publish` inside the image finds no file (plan 040 G1).
/// </summary>
[TestFixture]
public sealed class ImageContextTests
{
    private static readonly string Root = ProjectGraph.FindRoot(TestContext.CurrentContext.TestDirectory);

    private static IEnumerable<string> EmbeddedMarkdown() =>
        Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .SelectMany(project => XDocument.Load(project).Descendants("EmbeddedResource")
                .Select(resource => (string?)resource.Attribute("Include"))
                .Where(include => include?.EndsWith(".md", StringComparison.OrdinalIgnoreCase) == true)
                .Select(include => Path.GetRelativePath(Root, Path.Combine(Path.GetDirectoryName(project)!, include!))
                    .Replace('\\', '/')));

    [Test]
    public void Should_FindEmbeddedMarkdown_When_TheProjectsAreRead() => Assert.That(EmbeddedMarkdown(), Is.Not.Empty);

    [TestCaseSource(nameof(EmbeddedMarkdown))]
    public void Should_BeReadmittedToTheImageContext_When_AProjectEmbedsIt(string path)
    {
        var lines = File.ReadAllLines(Path.Combine(Root, "Dockerfile.dockerignore"));

        Assert.That(
            Array.IndexOf(lines, $"!backend/{path}"), Is.GreaterThan(Array.IndexOf(lines, "backend/**/*.md")),
            "a later line wins, so the exception has to follow the exclusion");
    }
}
