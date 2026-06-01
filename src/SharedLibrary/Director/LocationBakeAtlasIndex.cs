// BCOS-D8 — LocationBakeAtlasIndex (I-7 made real).
//
// Pure-static deterministic atlas key + index lookup for the
// 8-angle × day/night location bake space. Honors Five-Tier Pillar 2:
// hash-keyed asset reuse → atlas-hit short-circuits regeneration.
//
// Key bytes = canonical UTF-8 string of:
//   v1|<locationId>|<modelVersion>|<seed>|<angle>|<daypart>
// hashed Blake2b-256 → 64-hex lowercase.
//
// Reason namespace: "VL.cog.dir.asset.location".
// Charter: sealed records, primary-ctor only, no body validators,
//          pure-static, deterministic, no IO. Store abstraction is
//          read-only — D11 lands the signed-JSON persistent impl.

using System.Globalization;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Director;

/// <summary>One of the 8 cardinal+inter-cardinal camera angles for a location bake.</summary>
public enum LocationAngle
{
    N = 0, NE = 1, E = 2, SE = 3, S = 4, SW = 5, W = 6, NW = 7
}

/// <summary>Day/night daypart for a location bake.</summary>
public enum LocationDaypart
{
    Day = 0, Night = 1
}

/// <summary>
/// Deterministic key for one entry in the 8-angle × day/night atlas.
/// </summary>
public sealed record LocationAtlasKey(
    string LocationId,
    string ModelVersion,
    long Seed,
    LocationAngle Angle,
    LocationDaypart Daypart)
{
    /// <summary>Canonical hash, 64-hex lowercase, Blake2b-256 over canonical bytes.</summary>
    public string CanonicalHashHex() => LocationAtlasKeyCanonicalizer.HashHex(this);

    /// <summary>Canonical text form (the bytes that are hashed).</summary>
    public string CanonicalText() => LocationAtlasKeyCanonicalizer.CanonicalText(this);
}

/// <summary>Pure-static canonicalizer for <see cref="LocationAtlasKey"/>.</summary>
public static class LocationAtlasKeyCanonicalizer
{
    public static string CanonicalText(LocationAtlasKey k)
    {
        ArgumentNullException.ThrowIfNull(k);
        return string.Create(CultureInfo.InvariantCulture,
            $"v1|{k.LocationId}|{k.ModelVersion}|{k.Seed}|{k.Angle}|{k.Daypart}");
    }

    public static string HashHex(LocationAtlasKey k)
    {
        var bytes  = Encoding.UTF8.GetBytes(CanonicalText(k));
        var result = Blake2bHash.Hash(bytes, 32);
        var sb = new StringBuilder(64);
        foreach (var b in result.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}

/// <summary>
/// One materialised atlas entry on disk (post-bake). The store is the read
/// side; the bake pipeline is the write side and lands in BCOS-W.
/// </summary>
public sealed record LocationAtlasEntry(
    LocationAtlasKey Key,
    string Mp4Path,
    string PosterPngPath,
    DateTimeOffset BakedAtUtc);

/// <summary>Lookup verdict from <see cref="LocationBakeAtlasIndex"/>.</summary>
public enum AtlasLookupOutcome
{
    Hit = 0,
    Miss = 1
}

/// <summary>Full verdict carrying outcome, key hash, Reason, and (on Hit) the entry.</summary>
public sealed record AtlasReuseVerdict(
    AtlasLookupOutcome Outcome,
    string KeyHashHex,
    LocationAtlasEntry? Entry,
    string Reason);

/// <summary>Read-only store contract; D11 ships a signed-JSON impl, tests use in-memory.</summary>
public interface IAtlasStore
{
    LocationAtlasEntry? TryGet(string keyHashHex);
}

/// <summary>Pure-static index lookup over an <see cref="IAtlasStore"/>.</summary>
public static class LocationBakeAtlasIndex
{
    private const string Ns = "VL.cog.dir.asset.location";

    /// <summary>Lookup one key. Same input → identical verdict (incl. Reason).</summary>
    public static AtlasReuseVerdict Lookup(LocationAtlasKey key, IAtlasStore store)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(store);

        var hex   = LocationAtlasKeyCanonicalizer.HashHex(key);
        var entry = store.TryGet(hex);

        if (entry is null)
        {
            return new AtlasReuseVerdict(
                AtlasLookupOutcome.Miss,
                hex,
                null,
                string.Format(CultureInfo.InvariantCulture,
                    "{0}|atlas-miss:{1}:gen-required", Ns, hex));
        }

        // Sanity: store must hand back an entry whose key hashes the same.
        // If a store violates this, refuse loudly as a Miss with an explicit
        // contract reason — never silently trust a mismatched entry.
        var entryHex = LocationAtlasKeyCanonicalizer.HashHex(entry.Key);
        if (!string.Equals(entryHex, hex, StringComparison.Ordinal))
        {
            return new AtlasReuseVerdict(
                AtlasLookupOutcome.Miss,
                hex,
                null,
                string.Format(CultureInfo.InvariantCulture,
                    "{0}|atlas-miss:{1}:store-contract-violation:{2}", Ns, hex, entryHex));
        }

        return new AtlasReuseVerdict(
            AtlasLookupOutcome.Hit,
            hex,
            entry,
            string.Format(CultureInfo.InvariantCulture,
                "{0}|atlas-hit:{1}", Ns, hex));
    }
}

/// <summary>
/// In-memory <see cref="IAtlasStore"/> useful for tests and the journey
/// runtime's warm cache. Keyed by canonical hash hex.
/// </summary>
public sealed class InMemoryAtlasStore : IAtlasStore
{
    private readonly Dictionary<string, LocationAtlasEntry> _byHex;

    public InMemoryAtlasStore(IEnumerable<LocationAtlasEntry>? seed = null)
    {
        _byHex = new Dictionary<string, LocationAtlasEntry>(StringComparer.Ordinal);
        if (seed is null) return;
        foreach (var e in seed)
        {
            _byHex[LocationAtlasKeyCanonicalizer.HashHex(e.Key)] = e;
        }
    }

    public LocationAtlasEntry? TryGet(string keyHashHex)
        => _byHex.TryGetValue(keyHashHex, out var e) ? e : null;
}
