using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>
/// The issue preview cache — the Java <c>TrackerCache</c> (plan 029 D7). Keyed by person first: what one person's credential
/// could read is never served to another. A hit lives 60 s, a miss 10 s, and the least recently used of 2,000 entries goes first.
/// </summary>
/// <remarks>
/// Unlike the Java, the fetch runs outside the lock, so one slow tracker does not queue every other lookup. An answer fetched
/// while its owner was being forgotten is returned and not kept.
/// </remarks>
internal sealed class TrackerCache(TimeProvider time)
{
    public const int MaxEntries = 2000;

    private static readonly TimeSpan HitTtl = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan MissTtl = TimeSpan.FromSeconds(10);

    private readonly Lock gate = new();

    private readonly Dictionary<Key, LinkedListNode<Entry>> entries = [];

    /// <summary>Most recently used first.</summary>
    private readonly LinkedList<Entry> recency = new();

    private readonly Dictionary<Guid, long> forgotten = [];

    public async Task<TrackerIssue?> GetAsync(
        Guid userId,
        Guid bindingId,
        string issueId,
        Func<CancellationToken, Task<TrackerIssue?>> fetch,
        CancellationToken cancellationToken)
    {
        var key = new Key(userId, bindingId, issueId);
        long generation;
        lock (gate)
        {
            if (entries.TryGetValue(key, out var cached) && cached.Value.ExpiresAt > time.GetUtcNow())
            {
                recency.Remove(cached);
                recency.AddFirst(cached);
                Count("hit");
                return cached.Value.Issue;
            }

            generation = forgotten.GetValueOrDefault(userId);
        }

        Count("miss");
        var issue = await fetch(cancellationToken);
        lock (gate)
        {
            if (forgotten.GetValueOrDefault(userId) == generation)
            {
                Put(new Entry(key, issue, time.GetUtcNow() + (issue is null ? MissTtl : HitTtl)));
            }
        }

        return issue;
    }

    /// <summary>Drops one person's answers: a new or removed credential must not keep previewing what the old one could read.</summary>
    public void Forget(Guid userId)
    {
        lock (gate)
        {
            forgotten[userId] = forgotten.GetValueOrDefault(userId) + 1;
            foreach (var key in entries.Keys.Where(key => key.UserId == userId).ToList())
            {
                Remove(entries[key]);
            }
        }
    }

    private static void Count(string result) =>
        IntegrationTelemetry.TrackerCacheLookups.Add(1, new KeyValuePair<string, object?>("result", result));

    private void Put(Entry entry)
    {
        if (entries.TryGetValue(entry.Key, out var existing))
        {
            Remove(existing);
        }

        entries[entry.Key] = recency.AddFirst(entry);
        if (entries.Count > MaxEntries && recency.Last is { } eldest)
        {
            Remove(eldest);
        }
    }

    private void Remove(LinkedListNode<Entry> node)
    {
        entries.Remove(node.Value.Key);
        recency.Remove(node);
    }

    private readonly record struct Key(Guid UserId, Guid BindingId, string IssueId);

    private sealed record Entry(Key Key, TrackerIssue? Issue, DateTimeOffset ExpiresAt);
}
