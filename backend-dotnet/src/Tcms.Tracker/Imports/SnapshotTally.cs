namespace Tcms.Tracker.Imports;

/// <summary>
/// What one read pass has seen so far, in the order the source first showed it; <see cref="Snapshot"/> is the whole of it.
/// </summary>
internal sealed class SnapshotTally
{
    private readonly List<SourceIssue> issues = [];
    private readonly OrderedDictionary<string, SourceStatus> statuses = new(StringComparer.Ordinal);
    private readonly OrderedDictionary<string, SourceType> types = new(StringComparer.Ordinal);
    private readonly OrderedDictionary<string, SourceVersion> versions = new(StringComparer.Ordinal);
    private readonly OrderedDictionary<string, SourcePerson> people = new(StringComparer.Ordinal);
    private readonly OrderedDictionary<string, int> fieldValues = new(StringComparer.Ordinal);
    private int historyEntries;

    /// <summary>The issues read so far, which is also the next one's rank position.</summary>
    public int Issues => issues.Count;

    public void Add(SourceIssue issue) => issues.Add(issue);

    /// <summary>One issue in this status; the category is the one the status was first seen with.</summary>
    public void Status(string name, string category) =>
        statuses[name] = statuses.TryGetValue(name, out var seen)
            ? seen with { Count = seen.Count + 1 }
            : new SourceStatus(name, category, 1);

    /// <summary>One issue of this type.</summary>
    public void Type(string name, bool subtask) =>
        types[name] = types.TryGetValue(name, out var seen) ? seen with { Count = seen.Count + 1 } : new SourceType(name, subtask, 1);

    public void Version(string name, bool released) => versions.TryAdd(name, new SourceVersion(name, released));

    /// <summary>Somebody the source named; a blank name is nobody.</summary>
    public void Person(string name, string? email)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            people.TryAdd(name, new SourcePerson(name, email));
        }
    }

    /// <summary>One issue holding a value in a field this product does not import.</summary>
    public void FieldValue(string id) => fieldValues[id] = fieldValues.GetValueOrDefault(id) + 1;

    public void History(int entries) => historyEntries += entries;

    /// <summary>
    /// The snapshot. A counted field the catalogue cannot name is left out: a row reading <c>customfield_10237</c> tells the
    /// reader of the report nothing they can act on.
    /// </summary>
    public SourceProjectSnapshot Snapshot(IReadOnlyDictionary<string, SourceFieldMeta> catalogue)
    {
        var fields = new List<SourceField>();
        foreach (var (id, count) in fieldValues)
        {
            if (catalogue.TryGetValue(id, out var meta) && !string.IsNullOrWhiteSpace(meta.Name))
            {
                fields.Add(new SourceField(meta.Name, meta.Type, meta.Custom, count));
            }
        }

        return new SourceProjectSnapshot(
            [.. issues], [.. statuses.Values], [.. types.Values], [.. versions.Values], [.. people.Values], fields, historyEntries);
    }
}
