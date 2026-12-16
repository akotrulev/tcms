namespace Tcms.ContractGen;

/// <summary>
/// Finds <c>backend-dotnet/</c> from wherever the generator runs: inside it, below it (a test's
/// output folder), or at the repository root.
/// </summary>
public static class BackendRoot
{
    public const string SolutionFile = "Tcms.slnx";

    private const string BackendFolder = "backend-dotnet";

    public static string Find(string start, Func<string, bool> fileExists)
    {
        for (var dir = Path.GetFullPath(start); dir is not null; dir = Path.GetDirectoryName(dir))
        {
            if (fileExists(Path.Combine(dir, SolutionFile)))
            {
                return dir;
            }

            var nested = Path.Combine(dir, BackendFolder);
            if (fileExists(Path.Combine(nested, SolutionFile)))
            {
                return nested;
            }
        }

        throw new DirectoryNotFoundException($"No {SolutionFile} at or above {start}, nor in a {BackendFolder}/ beside one.");
    }
}
