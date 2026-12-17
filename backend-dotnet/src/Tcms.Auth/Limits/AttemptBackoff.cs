using Microsoft.Extensions.Logging;

namespace Tcms.Auth.Limits;

/// <summary>
/// A lockout with exponential backoff per key (the Java <c>AttemptBackoff</c>): <see cref="BackoffPolicy.Attempts"/>
/// inside the window lock the key for <see cref="BackoffPolicy.Lockout"/>, each next lock doubles, none exceeds
/// <see cref="BackoffPolicy.MaxLockout"/>.
/// </summary>
/// <remarks>
/// <para>An attempt is counted when it <em>starts</em>, atomically with the check: check-verify-record leaves a
/// bcrypt-sized gap through which a thousand concurrent guesses all pass. The caller reports only what changes the count —
/// <see cref="Succeeded"/> forgets the key, <see cref="BackoffTicket{TKey}.Release"/> hands back an unverified attempt.</para>
/// <para>A lockout must not keep somebody out forever: the lock is capped, a success after it forgets everything, and a key
/// quiet for a whole cap after its last lock is forgiven. In memory and in one process; the map is bounded by evicting keys
/// indistinguishable from never-seen, and past that grows with a warning.</para>
/// </remarks>
internal sealed partial class AttemptBackoff<TKey>(string name, BackoffPolicy policy, TimeProvider time, int maxTracked, ILogger logger)
    where TKey : notnull
{
    private readonly Dictionary<TKey, BackoffState> states = [];
    private readonly Lock gate = new();

    public int Tracked
    {
        get
        {
            lock (gate)
            {
                return states.Count;
            }
        }
    }

    public BackoffTicket<TKey> Acquire(TKey key)
    {
        var now = time.GetUtcNow();
        lock (gate)
        {
            if (states.Count >= maxTracked && !states.ContainsKey(key))
            {
                EvictIdle(now);
            }

            var before = states.GetValueOrDefault(key);
            var current = Settle(before, now);
            if (current.LockedAt(now) && current.LockedUntil is { } until)
            {
                return new BackoffTicket<TKey>(this, key, before, before ?? current, RateDecision.RefusedFor(until - now));
            }

            var after = Counted(current, now);
            states[key] = after;
            return new BackoffTicket<TKey>(this, key, before, after, RateDecision.Allow);
        }
    }

    /// <summary>A verified success: everything about the key is forgotten, lock history included.</summary>
    public void Succeeded(TKey key)
    {
        lock (gate)
        {
            states.Remove(key);
        }
    }

    /// <summary><c>lockout × 2^locks</c>, capped — by doubling, so no exponent can overflow.</summary>
    public TimeSpan LockFor(int locksServed)
    {
        var lockFor = policy.Lockout;
        for (var i = 0; i < locksServed && lockFor < policy.MaxLockout; i++)
        {
            lockFor *= 2;
        }

        return lockFor > policy.MaxLockout ? policy.MaxLockout : lockFor;
    }

    internal void Restore(TKey key, BackoffState expected, BackoffState? previous)
    {
        lock (gate)
        {
            if (!states.TryGetValue(key, out var held) || !held.Equals(expected))
            {
                return;
            }

            if (previous is null)
            {
                states.Remove(key);
            }
            else
            {
                states[key] = previous;
            }
        }
    }

    /// <summary>The state as of <paramref name="now"/>: a served lock and an expired window both start a new count.</summary>
    private BackoffState Settle(BackoffState? held, DateTimeOffset now)
    {
        if (held is null)
        {
            return new BackoffState(0, now, 0, null);
        }

        var state = held;
        if (state.LockedUntil is { } until && !state.LockedAt(now))
        {
            if (now >= until + policy.MaxLockout)
            {
                return new BackoffState(0, now, 0, null);
            }

            if (state.WindowStart < until)
            {
                state = state with { Attempts = 0, WindowStart = now };
            }
        }

        return now >= state.WindowStart + policy.Window ? state with { Attempts = 0, WindowStart = now } : state;
    }

    private BackoffState Counted(BackoffState state, DateTimeOffset now)
    {
        var attempts = state.Attempts + 1;
        return attempts < policy.Attempts
            ? state with { Attempts = attempts }
            : state with { Attempts = attempts, Locks = state.Locks + 1, LockedUntil = now + LockFor(state.Locks) };
    }

    private void EvictIdle(DateTimeOffset now)
    {
        foreach (var (key, state) in states.ToList())
        {
            if (Settle(state, now) is { Attempts: 0, Locks: 0 })
            {
                states.Remove(key);
            }
        }

        if (states.Count >= maxTracked)
        {
            LogOverCap(logger, name, maxTracked, states.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Lockout map '{Name}' is at its cap of {Cap} with {Live} live entries after eviction; the cap is being exceeded rather than the lockout being dropped")]
    private static partial void LogOverCap(ILogger logger, string name, int cap, int live);
}
