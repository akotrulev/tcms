using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>
/// The codec of <c>issue.acceptance_criteria</c>, and the only place that column's shape is known — the Java
/// <c>AcceptanceCriteria</c>. Its options are its own, so nothing about the wire's can change what a stored row means.
/// </summary>
internal static class CriteriaColumn
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <exception cref="InvalidOperationException">The column does not hold this shape: somebody edited the row by hand, and
    /// an empty list would silently drop their criteria.</exception>
    public static IReadOnlyList<AcceptanceCriteria> Parse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<AcceptanceCriteria>>(stored, Json) ?? [];
        }
        catch (JsonException unreadable)
        {
            throw new InvalidOperationException("issue.acceptance_criteria does not hold this module's shape", unreadable);
        }
    }

    public static string ToJson(IReadOnlyList<AcceptanceCriteria> criteria) => JsonSerializer.Serialize(criteria, Json);

    /// <summary>The stored rows as they are, ids and ticks kept, with <paramref name="texts"/> after them, unticked (plan 048).</summary>
    public static IReadOnlyList<AcceptanceCriteria> Appended(
        IReadOnlyList<AcceptanceCriteria> stored, IEnumerable<string> texts, IIdGenerator ids)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(ids);
        var next = stored.Count == 0 ? 0 : stored.Max(row => row.Position) + 1;
        return [.. stored, .. texts.Select((text, at) => new AcceptanceCriteria(false, ids.NewId(), next + at, text))];
    }

    /// <summary>The non-blank rows, stripped, numbered in the order sent and given new ids: the list is always written whole.</summary>
    public static IReadOnlyList<AcceptanceCriteria> Numbered(IEnumerable<(string? Text, bool Done)> rows, IIdGenerator ids)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(ids);
        return rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Text))
            .Select((row, position) => new AcceptanceCriteria(row.Done, ids.NewId(), position, row.Text!.Trim()))
            .ToList();
    }
}
