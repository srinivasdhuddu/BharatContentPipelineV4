// Bharat Cinema OS · Stage-1 Development · E1.A5 (D5) — cache-
// wrapping producer. Memoizes any IRenderSliceProducer behind an
// IRenderSliceCache keyed by canonical input bytes.
//
// Charter rules honoured:
//   #4 determinism : hit returns byte-equal cached RenderSlice.
//   #5 reason-trace: Ns used in LastReason telemetry.
//   #7             : sealed; only post-ctor mutable state is the
//                    diagnostic LastWasCacheHit / LastReason
//                    fields (telemetry, not domain state).
//   #12 honest     : memoizes Produce() only. Does not yet share
//                    underlying frame/voice/bgm assets across
//                    producers — that's the future asset library.

using SharedLibrary.Intelligence.Fusion;

namespace SharedLibrary.Intelligence.Lab.TierA.Cache;

/// <summary>
/// Wraps an <see cref="IRenderSliceProducer"/> behind an
/// <see cref="IRenderSliceCache"/>. Hit short-circuits the inner
/// producer entirely. Exposes <see cref="LastWasCacheHit"/> for
/// tests and lightweight telemetry.
/// </summary>
public sealed class CachedRenderSliceProducer : IRenderSliceProducer
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.cache.producer";

    private readonly IRenderSliceProducer _inner;
    private readonly IRenderSliceCache _cache;
    private readonly string _innerVersion;

    public CachedRenderSliceProducer(
        IRenderSliceProducer inner,
        IRenderSliceCache cache,
        string innerVersion)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _innerVersion = innerVersion ?? throw new ArgumentNullException(nameof(innerVersion));
    }

    /// <summary>True if the most recent <see cref="Produce"/> call hit the cache.</summary>
    public bool LastWasCacheHit { get; private set; }

    /// <summary>Reason text describing the last Produce decision.</summary>
    public string LastReason { get; private set; } = string.Empty;

    /// <summary>Cache key used by the last Produce call.</summary>
    public string LastKey { get; private set; } = string.Empty;

    public RenderSlice Produce(
        MeaningBundle bundle,
        AssetSlice assetSlice,
        string seed)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(assetSlice);
        ArgumentNullException.ThrowIfNull(seed);

        var key = CacheKey.Compute(bundle, assetSlice, seed, _innerVersion);
        LastKey = key;
        var keyPrefix = key[..8].ToLowerInvariant();

        if (_cache.TryGet(key, out var cached))
        {
            LastWasCacheHit = true;
            LastReason =
                $"{Ns}.hit.key-prefix={keyPrefix}.inner={_innerVersion}";
            return cached;
        }

        var fresh = _inner.Produce(bundle, assetSlice, seed);
        _cache.Put(key, fresh);
        LastWasCacheHit = false;
        LastReason =
            $"{Ns}.miss-then-store.key-prefix={keyPrefix}.inner={_innerVersion}." +
            $"manifest-prefix={fresh.ManifestJsonHex[..8].ToLowerInvariant()}";
        return fresh;
    }
}
