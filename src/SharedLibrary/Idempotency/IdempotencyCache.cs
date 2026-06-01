using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Idempotency;

/// <summary>
/// LEVEL3 Phase 17 — pure in-memory idempotency cache.
///
/// Key derivation:
///   - explicit <c>Idempotency-Key</c> header value when present, OR
///   - Blake2b-256 hex over the canonical-JSON bytes of the request
///     body (deterministic; same body ⇒ same key).
///
/// TTL is 24h by default. Expired entries are recomputed on next read.
///
/// Thread-safe via <see cref="ConcurrentDictionary{TKey,TValue}"/>;
/// pure stateless API (no DI footprint).
/// </summary>
public sealed class IdempotencyCache
{
    private const string Ns = "VL.fuse.idempotency";

    public static readonly TimeSpan DefaultTtl = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<string, Entry> _entries
        = new(StringComparer.Ordinal);
    private readonly Func<DateTime> _now;
    private readonly TimeSpan _ttl;

    public IdempotencyCache() : this(() => DateTime.UtcNow, DefaultTtl) { }
    public IdempotencyCache(TimeSpan ttl) : this(() => DateTime.UtcNow, ttl) { }
    public IdempotencyCache(Func<DateTime> nowUtc, TimeSpan ttl)
    {
        _now = nowUtc ?? throw new ArgumentNullException(nameof(nowUtc));
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));
        _ttl = ttl;
    }

    public sealed record Entry(string ResponseBody, DateTime ExpiresAtUtc);

    /// <summary>Returns the cached body if present and unexpired,
    /// else <c>null</c>. Expired entries are evicted lazily.</summary>
    public string? Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (!_entries.TryGetValue(key, out var e)) return null;
        if (e.ExpiresAtUtc <= _now())
        {
            _entries.TryRemove(key, out _);
            return null;
        }
        return e.ResponseBody;
    }

    /// <summary>Stores the body under the key; overwrites on collision.</summary>
    public void Put(string key, string responseBody)
    {
        if (string.IsNullOrEmpty(key)) throw new ArgumentException("key required", nameof(key));
        if (responseBody is null) throw new ArgumentNullException(nameof(responseBody));
        var entry = new Entry(responseBody, _now() + _ttl);
        _entries[key] = entry;
    }

    public int Count => _entries.Count;

    public void Clear() => _entries.Clear();

    /// <summary>Resolve a key from the explicit header value or, when
    /// absent/blank, by hashing canonical-JSON bytes of the body.
    /// Pure deterministic — same body ⇒ same key.</summary>
    public static string ResolveKey(string? explicitHeader, byte[]? canonicalBodyBytes)
    {
        if (!string.IsNullOrWhiteSpace(explicitHeader))
            return $"hdr:{explicitHeader.Trim()}";
        var bytes = canonicalBodyBytes ?? Array.Empty<byte>();
        var hash = Blake2bHash.Hash(bytes, 32);
        var hex = Convert.ToHexString(hash.Digest).ToLowerInvariant();
        return $"body:{hex}";
    }

    /// <summary>Canonical-JSON byte projection for any object. Stable
    /// key order via <see cref="JsonNamingPolicy.CamelCase"/>.</summary>
    public static byte[] CanonicalJson<T>(T value)
    {
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            JsonSerializer.Serialize(writer, value, opts);
        }
        return ms.ToArray();
    }
}
