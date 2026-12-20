using System.Text.RegularExpressions;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The repository documents the schema tests compare the database against, copied into the test output under
/// their repository paths (<c>repo/docs/specs/openapi.yaml</c>) by the project file. A missing one is a build
/// defect, named as such, never an empty comparison.
/// </summary>
public static class RepositoryFiles
{
    public const string ErdSpec = "docs/specs/2026-07-30-tcms-erd.md";
    public const string Contract = "docs/specs/openapi.yaml";
    public const string RolesSpec = "docs/specs/2026-07-30-tcms-roles-permissions-naming.md";
    public const string SpaPermissions = "frontend/src/lib/permissions.ts";

    public static async Task<string> ReadAllTextAsync(string repositoryPath, CancellationToken cancellationToken)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "repo", repositoryPath);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"{repositoryPath} is not in the test output; Tcms.IntegrationTests.csproj links it as repo/{repositoryPath}.",
                path);
        }

        return await File.ReadAllTextAsync(path, cancellationToken);
    }

    public static async Task<IReadOnlyList<string>> ReadAllLinesAsync(string repositoryPath, CancellationToken cancellationToken)
    {
        var text = await ReadAllTextAsync(repositoryPath, cancellationToken);
        return text.ReplaceLineEndings("\n").Split('\n');
    }

    /// <summary>The repository paths of every file matching <paramref name="pattern"/> linked under <paramref name="repositoryDirectory"/>.</summary>
    public static IReadOnlyList<string> FilesUnder(string repositoryDirectory, string pattern)
    {
        var root = Path.Combine(AppContext.BaseDirectory, "repo");
        var directory = Path.Combine(root, repositoryDirectory);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(
                $"{repositoryDirectory} is not in the test output; Tcms.IntegrationTests.csproj links it as repo/{repositoryDirectory}.");
        }

        return Directory.EnumerateFiles(directory, pattern, SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Those of <paramref name="repositoryPaths"/> whose text holds an <c>INSERT INTO</c>, <c>UPDATE</c> or <c>DELETE FROM</c>
    /// naming <paramref name="table"/>.
    /// </summary>
    public static async Task<IReadOnlyList<string>> WritersOfAsync(
        string table, IReadOnlyList<string> repositoryPaths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repositoryPaths);
        var write = new Regex(
            $@"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM)\s+(public\.)?{Regex.Escape(table)}\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(5));
        var writers = new List<string>();
        foreach (var path in repositoryPaths)
        {
            if (write.IsMatch(await ReadAllTextAsync(path, cancellationToken)))
            {
                writers.Add(path);
            }
        }

        return writers;
    }
}
