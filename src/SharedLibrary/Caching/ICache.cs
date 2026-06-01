using System;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Caching;

/// <summary>
/// PERF.3 — minimal cache abstraction shared across services.
///
/// Two implementations live in this folder:
///   • <see cref="InMemoryCache"/>  — process-local, used by tests + dev mode.
///   • <see cref="RedisCache"/>     — distributed, used in compose / prod.
///
/// Choice is a configuration concern — services call <c>AddBharatCaching(config)</c>
/// (see <see cref="CachingExtensions"/>) and the right implementation is wired
/// based on the presence of <c>BHARAT_REDIS__CONNECTION</c>.
///
/// Cache keys MUST come from <see cref="CacheKey"/> helpers so the namespace
/// (<c>script:</c>, <c>translate:</c>, <c>image:</c>, <c>bgm:</c>) is consistent
/// across producers and the hit-rate floors in <c>docs/perf-budgets.md §3</c>
/// can be tracked centrally via OBS.4 metrics.
/// </summary>
public interface ICache
{
    /// <summary>Returns the value if present, else <c>default</c> + <c>found=false</c>.</summary>
    ValueTask<(bool Found, T? Value)> TryGetAsync<T>(string key, CancellationToken ct = default);

    /// <summary>Sets value with TTL.  TTL is required — caches without expiry are bugs.</summary>
    ValueTask SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default);

    /// <summary>Invalidates a single key.  Idempotent — missing keys are a no-op.</summary>
    ValueTask RemoveAsync(string key, CancellationToken ct = default);

    /// <summary>Invalidates every key sharing a prefix (e.g. <c>"image:"</c>).</summary>
    ValueTask RemoveByPrefixAsync(string prefix, CancellationToken ct = default);
}
