using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// An <c>export-company</c> archive read back whole, in entry order: the bytes of every entry, the walked tables'
/// rows (<c>tables/&lt;name&gt;.jsonl</c>, one JSON object per line) and the manifest. The searches the Java test
/// ran over the bytes — another company's identifiers, a credential's value — are here so a test body stays linear.
/// </summary>
public sealed class ExportArchive
{
    public const string ManifestEntry = "manifest.json";

    private static readonly JsonSerializerOptions ManifestOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    private readonly IReadOnlyList<KeyValuePair<string, byte[]>> entries;

    private ExportArchive(IReadOnlyList<KeyValuePair<string, byte[]>> entries) => this.entries = entries;

    public IReadOnlyList<string> EntryNames => entries.Select(entry => entry.Key).ToList();

    public ExportManifestDto Manifest
    {
        get
        {
            var text = Text(ManifestEntry);
            try
            {
                return JsonSerializer.Deserialize<ExportManifestDto>(text, ManifestOptions)
                    ?? throw new AssertionException($"{ManifestEntry} is JSON null");
            }
            catch (JsonException invalid)
            {
                throw new AssertionException(
                    $"{ManifestEntry} does not read as {nameof(ExportManifestDto)} at {invalid.Path}: {invalid.Message}"
                    + $"{Environment.NewLine}{text}",
                    invalid);
            }
        }
    }

    public static async Task<ExportArchive> ReadAsync(string path, CancellationToken cancellationToken)
    {
        await using var zip = await ZipFile.OpenReadAsync(path, cancellationToken);
        var read = new List<KeyValuePair<string, byte[]>>();
        foreach (var entry in zip.Entries)
        {
            await using var content = await entry.OpenAsync(cancellationToken);
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            read.Add(new KeyValuePair<string, byte[]>(entry.FullName, buffer.ToArray()));
        }

        return new ExportArchive(read);
    }

    /// <summary>The bytes of <paramref name="entry"/>; null when the archive has no such entry.</summary>
    public byte[]? Bytes(string entry) => entries.FirstOrDefault(pair => pair.Key == entry).Value;

    public string Text(string entry) =>
        Encoding.UTF8.GetString(Bytes(entry) ?? throw new AssertionException($"the archive has no entry {entry}: {string.Join(", ", EntryNames)}"));

    /// <summary>How many rows <paramref name="table"/>'s entry holds; -1 when the archive has no entry for it.</summary>
    public long RowsOf(string table) => Bytes(TableEntry(table)) is { } content ? LinesOf(content).Count : -1;

    /// <summary>Every property name any exported row of <paramref name="table"/> carries.</summary>
    public IReadOnlySet<string> ColumnsOf(string table) =>
        RowsAsJson(table).SelectMany(row => row.EnumerateObject().Select(property => property.Name)).ToHashSet(StringComparer.Ordinal);

    /// <summary><paramref name="column"/>'s value in each exported row of <paramref name="table"/>, as JSON text reads it.</summary>
    public IReadOnlyList<string> ValuesOf(string table, string column) =>
        RowsAsJson(table)
            .Where(row => row.TryGetProperty(column, out _))
            .Select(row => row.GetProperty(column) is { ValueKind: JsonValueKind.String } text ? text.GetString() ?? string.Empty : row.GetProperty(column).GetRawText())
            .ToList();

    /// <summary><c>entry: needle</c> for every entry whose text contains one of <paramref name="needles"/>.</summary>
    public IReadOnlyList<string> EntriesCarrying(IEnumerable<string> needles)
    {
        var searched = needles.ToList();
        return entries
            .SelectMany(entry => searched
                .Where(needle => Encoding.UTF8.GetString(entry.Value).Contains(needle, StringComparison.Ordinal))
                .Select(needle => $"{entry.Key}: {needle}"))
            .ToList();
    }

    /// <summary>The entries, the manifest aside, whose names or bytes differ from <paramref name="other"/>'s.</summary>
    public IReadOnlyList<string> EntriesDifferingFrom(ExportArchive other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return EntryNames
            .Union(other.EntryNames)
            .Where(name => name != ManifestEntry)
            .Where(name => !(Bytes(name) is { } mine && other.Bytes(name) is { } theirs && mine.AsSpan().SequenceEqual(theirs)))
            .ToList();
    }

    public static string TableEntry(string table) => $"tables/{table}.jsonl";

    public static string EvidenceEntry(string storageKey) => $"blobs/evidence/{storageKey}";

    private IEnumerable<JsonElement> RowsAsJson(string table) =>
        Bytes(TableEntry(table)) is { } content
            ? LinesOf(content).Select(line => JsonDocument.Parse(line).RootElement.Clone())
            : throw new AssertionException($"the archive has no entry for table {table}");

    private static List<string> LinesOf(byte[] content) =>
        Encoding.UTF8.GetString(content).Split('\n').Where(line => line.Length > 0).ToList();
}
