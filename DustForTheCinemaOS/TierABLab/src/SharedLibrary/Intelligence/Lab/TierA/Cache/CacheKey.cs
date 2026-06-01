// Bharat Cinema OS · Stage-1 Development · E1.A5 (D5) — pure-static
// canonical cache-key derivation.
//
// CIL #2: cache key = Blake2b-256 of canonical UTF-8 bytes binding
// (producer version, every bundle hash, asset resolution hash, seed).
// Tampering with ANY of these → different key → cold re-run.
//
// Charter rule #5: Ns echoed in caller's reason; this primitive is
// pure-static (charter #7) so it carries no reason itself.

using System.Text;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA.Cache;

/// <summary>
/// Deterministic cache-key derivation. Same inputs → byte-equal hex
/// (charter rule #4). Hex is uppercase 64-char Blake2b-256.
/// </summary>
public static class CacheKey
{
    /// <summary>Reason-trace namespace for caller annotation.</summary>
    public const string Ns = "cinema.dev.tierA.cache.key";

    /// <summary>Key-schema version (baked into the canonical bytes).</summary>
    public const string Schema = "cache.v1";

    public static string Compute(
        MeaningBundle bundle,
        AssetSlice assetSlice,
        string seed,
        string producerVersion)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(assetSlice);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(producerVersion);

        var canonical =
            $"{Schema}|producer={producerVersion}|" +
            $"trace={bundle.TraceId.Value}|" +
            $"field={bundle.FieldHashHex}|" +
            $"symbol={bundle.SymbolHashHex}|" +
            $"world={bundle.WorldTickHashHex}|" +
            $"tensor={bundle.TensorHashHex}|" +
            $"beat={bundle.BeatHashHex}|" +
            $"music={bundle.MusicHashHex}|" +
            $"assets={assetSlice.ResolutionTraceHashHex}|" +
            $"seed={seed}";
        var digest = Blake2bHash.Hash(Encoding.UTF8.GetBytes(canonical), 32).Digest;
        return Convert.ToHexString(digest);
    }
}
