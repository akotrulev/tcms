namespace Tcms.Project;

/// <summary>Field errors in the order they were found, each field's messages in order — the Java <c>LinkedHashMap</c> of lists.</summary>
internal sealed class FieldErrors
{
    private readonly Dictionary<string, List<string>> byField = new(StringComparer.Ordinal);
    private readonly List<string> order = [];

    public bool IsEmpty => order.Count == 0;

    public void Add(string field, string message)
    {
        if (!byField.TryGetValue(field, out var messages))
        {
            messages = [];
            byField[field] = messages;
            order.Add(field);
        }

        messages.Add(message);
    }

    /// <summary>Replaces whatever <paramref name="field"/> held with the one <paramref name="message"/>.</summary>
    public void Set(string field, string message)
    {
        if (byField.TryGetValue(field, out var messages))
        {
            messages.Clear();
            messages.Add(message);
            return;
        }

        Add(field, message);
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> ToDictionary() =>
        order.ToDictionary(field => field, IReadOnlyList<string> (field) => byField[field].ToArray(), StringComparer.Ordinal);
}
