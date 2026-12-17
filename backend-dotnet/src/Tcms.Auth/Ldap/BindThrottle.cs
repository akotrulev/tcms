using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace Tcms.Auth.Ldap;

/// <summary>
/// Failed directory binds per (provider, address), in memory — the Java <c>BindThrottle</c>. Checked <em>before</em> the
/// directory is contacted, because each failed bind also counts against the customer's own lockout. Lost on restart and
/// per-instance by design: it protects the directory from this instance's traffic, and a restart forgets at most a
/// minute's guesses.
/// </summary>
internal sealed class BindThrottle(IOptions<LdapOptions> options, TimeProvider time)
{
    /// <summary>A bound on memory: past it, expired entries are swept before another is added.</summary>
    internal const int MaxTracked = 10_000;

    private readonly ConcurrentDictionary<Key, Failures> failures = new();

    internal int Tracked => failures.Count;

    public bool MayBind(Guid providerId, string? identifier)
    {
        var key = KeyFor(providerId, identifier);
        if (!failures.TryGetValue(key, out var held))
        {
            return true;
        }

        if (Expired(held, time.GetUtcNow()))
        {
            failures.TryRemove(key, out _);
            return true;
        }

        return held.Count < options.Value.MaxBindAttempts;
    }

    public void RecordFailure(Guid providerId, string? identifier)
    {
        var now = time.GetUtcNow();
        if (failures.Count >= MaxTracked)
        {
            foreach (var entry in failures.Where(entry => Expired(entry.Value, now)))
            {
                failures.TryRemove(entry.Key, out _);
            }
        }

        failures.AddOrUpdate(
            KeyFor(providerId, identifier),
            _ => new Failures(1, now),
            (_, held) => Expired(held, now) ? new Failures(1, now) : held with { Count = held.Count + 1 });
    }

    public void RecordSuccess(Guid providerId, string? identifier) => failures.TryRemove(KeyFor(providerId, identifier), out _);

    private bool Expired(Failures held, DateTimeOffset now) => now > held.First + options.Value.BindLockout;

    private static Key KeyFor(Guid providerId, string? identifier) => new(providerId, identifier?.ToLowerInvariant() ?? string.Empty);

    private sealed record Key(Guid ProviderId, string Identifier);

    private sealed record Failures(int Count, DateTimeOffset First);
}
