using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tcms.Server.UnitTests;

/// <summary>
/// The <c>appsettings*.json</c> files in the .NET tree, read as text rather than through configuration binding — the defect
/// D4 guards against lives in the committed text, and a check over the resolved value passes it (CLAUDE.md "Working
/// agreement", the §108 key).
/// </summary>
internal static partial class CommittedSettings
{
    /// <summary>The .NET tree's root: the directory holding <c>Tcms.slnx</c>, found upwards from the test binaries.</summary>
    public static DirectoryInfo Root()
    {
        for (var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tcms.slnx")))
            {
                return directory;
            }
        }

        throw new DirectoryNotFoundException($"No Tcms.slnx above {TestContext.CurrentContext.TestDirectory}.");
    }

    /// <summary>Every <c>appsettings*.json</c> under <paramref name="root"/>, build output excluded.</summary>
    public static IReadOnlyList<FileInfo> Files(DirectoryInfo root) =>
        [.. root.EnumerateFiles("appsettings*.json", SearchOption.AllDirectories)
            .Where(file => !file.FullName.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))];

    /// <summary>
    /// The colon-joined keys of <paramref name="json"/> that name a secret (<c>Secret</c>, <c>Password</c>, ending
    /// <c>Key</c>, or an <c>OTEL_EXPORTER_OTLP_*HEADERS</c> variable, which carries the collector's credential) and carry a
    /// non-empty value. An empty string is allowed: it documents the key and binds as missing.
    /// </summary>
    public static IReadOnlyList<string> SecretsIn(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var found = new List<string>();
        Walk(document.RootElement, string.Empty, found);
        return found;
    }

    private static void Walk(JsonElement element, string path, List<string> found)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                Walk(property.Value, path.Length == 0 ? property.Name : $"{path}:{property.Name}", found);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var item in element.EnumerateArray())
            {
                Walk(item, $"{path}:{index++}", found);
            }
        }
        else if (SecretName().IsMatch(path.Split(':')[^1]) && HasValue(element))
        {
            found.Add(path);
        }
    }

    private static bool HasValue(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Null => false,
            JsonValueKind.String => element.GetString()!.Length > 0,
            _ => true,
        };

    [GeneratedRegex("Secret|Password|Key$|^OTEL_EXPORTER_OTLP_([A-Z]+_)?HEADERS$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretName();
}
