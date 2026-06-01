using System;
using System.Threading;
using System.Threading.Tasks;

namespace SharedLibrary.Caching;

/// <summary>
/// PERF.3 — distributed <see cref="ICache"/> placeholder for the Redis path.
///
/// Concrete implementation deliberately deferred to DEPLOY.x to keep this commit
/// zero-net-new-package on SharedLibrary (Redis client + serialization deps land
/// alongside the compose-network wiring).  The contract here is the locked surface
/// every consumer codes against; a sealed concrete subclass overriding the four
/// methods is the only thing that changes when Redis lands.
///
/// Until then any call <see cref="UseInMemoryFallback"/> can be flipped on so
/// services calling <see cref="ICache"/> in production-config get the in-memory
/// behaviour (intended for the migration window only — DEPLOY.x flips this off).
/// </summary>
public class RedisCache : ICache
{
    private readonly InMemoryCache _fallback = new();
    private readonly bool _useFallback;

    public RedisCache(string? connectionString, bool useInMemoryFallback = true)
    {
        ConnectionString = connectionString;
        _useFallback = useInMemoryFallback || string.IsNullOrWhiteSpace(connectionString);
    }

    public string? ConnectionString { get; }
    public bool UseInMemoryFallback => _useFallback;

    public ValueTask<(bool Found, T? Value)> TryGetAsync<T>(string key, CancellationToken ct = default) =>
        _useFallback ? _fallback.TryGetAsync<T>(key, ct) : ConnectAndGetAsync<T>(key, ct);

    public ValueTask SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default) =>
        _useFallback ? _fallback.SetAsync(key, value, ttl, ct) : ConnectAndSetAsync(key, value, ttl, ct);

    public ValueTask RemoveAsync(string key, CancellationToken ct = default) =>
        _useFallback ? _fallback.RemoveAsync(key, ct) : ConnectAndRemoveAsync(key, ct);

    public ValueTask RemoveByPrefixAsync(string prefix, CancellationToken ct = default) =>
        _useFallback ? _fallback.RemoveByPrefixAsync(prefix, ct) : ConnectAndRemoveByPrefixAsync(prefix, ct);

    // ---- DEPLOY.x replaces the four stubs below with real StackExchange.Redis calls.

    protected virtual ValueTask<(bool, T?)> ConnectAndGetAsync<T>(string key, CancellationToken ct) =>
        throw new NotImplementedException("Redis-backed ICache lands at DEPLOY.x; flip UseInMemoryFallback=true until then.");

    protected virtual ValueTask ConnectAndSetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct) =>
        throw new NotImplementedException("Redis-backed ICache lands at DEPLOY.x.");

    protected virtual ValueTask ConnectAndRemoveAsync(string key, CancellationToken ct) =>
        throw new NotImplementedException("Redis-backed ICache lands at DEPLOY.x.");

    protected virtual ValueTask ConnectAndRemoveByPrefixAsync(string prefix, CancellationToken ct) =>
        throw new NotImplementedException("Redis-backed ICache lands at DEPLOY.x.");
}
