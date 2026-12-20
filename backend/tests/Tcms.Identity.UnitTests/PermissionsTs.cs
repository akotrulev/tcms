using System.Text.RegularExpressions;

namespace Tcms.Identity.UnitTests;

/// <summary>Reads the keys of <c>permissionAreas</c> in <c>frontend/src/lib/permissions.ts</c>, which the project file links into the output.</summary>
internal static partial class PermissionsTs
{
    private const string Start = "export const permissionAreas";
    private const string End = "} as const satisfies Record<PermissionKey, Area>";

    public static IReadOnlyList<string> Keys()
    {
        var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "repo", "frontend", "src", "lib", "permissions.ts");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                "frontend/src/lib/permissions.ts is not in the test output; Tcms.Identity.UnitTests.csproj links it.", path);
        }

        var text = File.ReadAllText(path);
        var from = text.IndexOf(Start, StringComparison.Ordinal);
        var to = text.IndexOf(End, from + 1, StringComparison.Ordinal);
        if (from < 0 || to < 0)
        {
            throw new InvalidDataException($"permissions.ts no longer declares '{Start}' … '{End}'.");
        }

        return [.. AreaEntry().Matches(text[from..to]).Select(match => match.Groups["key"].Value)];
    }

    [GeneratedRegex(@"^\s*'(?<key>[a-z_]+:[a-z_]+)':\s*'[a-z]+'", RegexOptions.Multiline)]
    private static partial Regex AreaEntry();
}
