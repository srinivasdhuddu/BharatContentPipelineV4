// Bharat Cinema OS · Stage-1 Development · E1.A5 (D5) — IRenderSliceCache
// contract. Implementations memoize RenderSlice values keyed by a
// canonical hex string. Hit MUST return the slice byte-equal to the
// value that was originally Put (Manifest + Reason + Engine +
// ScriptSource + Blends + HDRI + CyclesShotIndices).
//
// CIL #2 (seed-replayable inference cache): keying is the caller's
// responsibility — see CacheKey.Compute(...). Implementations are
// pure key-value stores.

using SharedLibrary.Intelligence.Fusion;

namespace SharedLibrary.Intelligence.Lab.TierA.Cache;

/// <summary>
/// Key-value store for <see cref="RenderSlice"/> values. Hit MUST
/// return a slice byte-equal to the one previously
/// <see cref="Put"/>.
/// </summary>
public interface IRenderSliceCache
{
    /// <summary>Returns true + cached slice when the key is present.</summary>
    bool TryGet(string key, out RenderSlice slice);

    /// <summary>Stores or overwrites the slice at the given key.</summary>
    void Put(string key, RenderSlice slice);
}
