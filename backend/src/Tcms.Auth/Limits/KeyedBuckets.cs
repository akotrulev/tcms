using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Tcms.Auth.Limits;

/// <summary>
/// One <see cref="GcraBucket"/> per key, with a soft bound on how many are held (the Java <c>KeyedBuckets</c>). At the
/// bound only <em>full</em> buckets are dropped — forgetting a partial one would hand its owner a fresh allowance exactly
/// when somebody is hammering the map. If that frees nothing, the map grows past the bound with a warning: an untracked
/// caller is an unlimited one.
/// </summary>
internal sealed partial class KeyedBuckets<TKey>(string name, int burst, int perMinute, int maxTracked, ILogger logger)
    where TKey : notnull
{
    private readonly ConcurrentDictionary<TKey, GcraBucket> buckets = new();

    public int Count => buckets.Count;

    public RateDecision Spend(TKey key, long nowMillis) => BucketFor(key, nowMillis).Spend(nowMillis);

    private GcraBucket BucketFor(TKey key, long nowMillis)
    {
        if (buckets.TryGetValue(key, out var existing))
        {
            return existing;
        }

        if (buckets.Count >= maxTracked)
        {
            EvictIdle(nowMillis);
        }

        return buckets.GetOrAdd(key, _ => new GcraBucket(burst, perMinute));
    }

    private void EvictIdle(long nowMillis)
    {
        foreach (var (key, bucket) in buckets)
        {
            if (bucket.IsFullAt(nowMillis))
            {
                buckets.TryRemove(new KeyValuePair<TKey, GcraBucket>(key, bucket));
            }
        }

        if (buckets.Count >= maxTracked)
        {
            LogOverCap(logger, name, maxTracked, buckets.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Rate-limit bucket map '{Name}' is at its cap of {Cap} with {Live} live entries after eviction; the cap is being exceeded rather than the limit being dropped")]
    private static partial void LogOverCap(ILogger logger, string name, int cap, int live);
}
