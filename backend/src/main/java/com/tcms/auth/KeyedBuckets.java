package com.tcms.auth;

import java.util.Iterator;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;

/**
 * One {@link GcraBucket} per key, with a bound on how many are held.
 *
 * <h2>Eviction drops only full buckets</h2>
 *
 * <p>A full bucket is one whose owner has been idle long enough to be indistinguishable from a
 * key that has never been seen, so forgetting it changes no answer this class would give. Nothing
 * else is dropped: evicting a <em>partial</em> bucket would hand its owner a fresh allowance, which
 * is a bypass that arrives exactly when the map is under pressure — that is, when somebody is
 * hammering it.
 *
 * <p>If that frees nothing the map is allowed to grow past the cap, with a warning. The
 * alternative is to stop tracking, and an untracked caller is an unlimited one. Where the key is
 * something a stranger chooses (an invitation token, an address), the caller is responsible for
 * bounding how fast new keys can arrive — {@link PublicRouteLimitFilter} spends its global bucket
 * before it creates a per-token one for exactly that reason.
 */
final class KeyedBuckets<K> {

    private static final Logger log = LoggerFactory.getLogger(KeyedBuckets.class);

    private final String name;
    private final int burst;
    private final int perMinute;
    private final int maxTracked;
    private final Map<K, GcraBucket> buckets = new ConcurrentHashMap<>();

    /** @param name what the key is, for the one log line an operator will read about this map */
    KeyedBuckets(String name, int burst, int perMinute, int maxTracked) {
        this.name = name;
        this.burst = burst;
        this.perMinute = perMinute;
        this.maxTracked = maxTracked;
    }

    RateDecision spend(K key, long nowMillis) {
        return bucketFor(key, nowMillis).spend(nowMillis);
    }

    int size() {
        return buckets.size();
    }

    private GcraBucket bucketFor(K key, long nowMillis) {
        GcraBucket existing = buckets.get(key);
        if (existing != null) {
            return existing;
        }
        if (buckets.size() >= maxTracked) {
            evictIdle(nowMillis);
        }
        return buckets.computeIfAbsent(key, ignored -> new GcraBucket(burst, perMinute));
    }

    private void evictIdle(long nowMillis) {
        int before = buckets.size();
        Iterator<GcraBucket> candidates = buckets.values().iterator();
        while (candidates.hasNext()) {
            if (candidates.next().isFullAt(nowMillis)) {
                candidates.remove();
            }
        }
        if (buckets.size() >= maxTracked) {
            log.warn("Rate-limit bucket map '{}' is at its cap of {} with {} live entries after "
                            + "eviction — every entry is a {} that is actively calling. "
                            + "The cap is being exceeded rather than the limit being dropped.",
                    name, maxTracked, buckets.size(), name);
        } else {
            log.debug("Evicted {} idle '{}' rate-limit buckets", before - buckets.size(), name);
        }
    }
}
