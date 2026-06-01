using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Caching;

/// <summary>
/// PERF.3 — process-local <see cref="ICache"/> backed by a <see cref="ConcurrentDictionary{TKey,TValue}"/>.
/// Used by tests, dev mode, and any service that opts out of Redis.  Honours TTL via
/// stored expiry timestamps; expired entries are purged lazily on read.
/// </summary>
public sealed class InMemoryCache : ICache
{
    private readonly ConcurrentDictionary<string, Entry> _store = new(StringComparer.Ordinal);

    public ValueTask<(bool Found, T? Value)> TryGetAsync<T>(string key, CancellationToken ct = default)
    {
        if (_store.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAtUtc > DateTimeOffset.UtcNow)
            {
                if (entry.Value is T typed) return ValueTask.FromResult<(bool, T?)>((true, typed));
            }
            else
            {
                _store.TryRemove(key, out _);
            }
        }
        return ValueTask.FromResult<(bool, T?)>((false, default));
    }

    public ValueTask SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default)
    {
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl), "TTL must be positive — caches without expiry are bugs.");
        _store[key] = new Entry(value!, DateTimeOffset.UtcNow + ttl);
        return ValueTask.CompletedTask;
    }

    public ValueTask RemoveAsync(string key, CancellationToken ct = default)
    {
        _store.TryRemove(key, out _);
        return ValueTask.CompletedTask;
    }

    public ValueTask RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        foreach (var k in _store.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
            _store.TryRemove(k, out _);
        return ValueTask.CompletedTask;
    }

    private sealed record Entry(object Value, DateTimeOffset ExpiresAtUtc);
}
