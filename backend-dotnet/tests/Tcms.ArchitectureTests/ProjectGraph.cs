using System.Xml.Linq;

namespace Tcms.ArchitectureTests;

internal static class ProjectGraph
{
    public static string FindRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Tcms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException($"No Tcms.slnx at or above {start}.");
    }

    public static IReadOnlyList<ProjectNode> Read(string root, string folder) =>
        Directory.EnumerateFiles(Path.Combine(root, folder), "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(path => new ProjectNode(Relative(root, path), References(root, path)))
            .OrderBy(node => node.Path, StringComparer.Ordinal)
            .ToList();

    private static List<string> References(string root, string project)
    {
        var dir = Path.GetDirectoryName(project)
            ?? throw new ArgumentException($"{project} is not a file path.", nameof(project));
        return XDocument.Load(project)
            .Descendants("ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .OfType<string>()
            .Select(include => Relative(root, Path.GetFullPath(Path.Combine(dir, include.Replace('\\', '/')))))
            .ToList();
    }

    private static string Relative(string root, string path) =>
        Path.GetRelativePath(root, path).Replace('\\', '/');
}
