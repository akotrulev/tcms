namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The <c>KEY=value</c> lines compose reads at the repo root: <c>.env</c> when it exists, else
/// <c>.env.example</c>, which <c>.env</c> is copied from.
/// </summary>
public static class ComposeEnvironment
{
    public static IReadOnlyDictionary<string, string> Read()
    {
        var root = RepositoryRoot();
        var file = new[] { ".env", ".env.example" }
            .Select(name => Path.Combine(root, name))
            .First(File.Exists);
        return File.ReadLines(file)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#') && line.Contains('=', StringComparison.Ordinal))
            .Select(line => line.Split('=', 2))
            .GroupBy(pair => pair[0], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last()[1], StringComparer.Ordinal);
    }

    /// <summary>The nearest directory above the test output that holds <c>compose.yaml</c>.</summary>
    public static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "compose.yaml")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException($"No compose.yaml above {AppContext.BaseDirectory}.");
    }
}
