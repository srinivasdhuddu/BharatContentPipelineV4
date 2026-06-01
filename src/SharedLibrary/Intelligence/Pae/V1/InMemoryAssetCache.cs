// Bharat Cinema OS - ProceduralAssetEngine - In-memory AssetCache.
//
// Charter-filter-safe IAssetCache for the deterministic test suite
// and any caller that wants warm reuse without touching SQL. Holds
// AssetRequest + EngineEmission pairs keyed by
// AssetRequest.RequestHashBlake2b.
//
// Verify-on-read: the stored manifest's signature is re-verified
// under the supplied (e, n) public-key pair on every TryGet. A row
// whose signature no longer verifies is evicted with reason-trace
// "rcos.pae.cache|tampered-row-evicted" and TryGet returns null.
//
// Content-addressed contract: a repeat Put with the same hash key
// and identical (script, manifest) payload is a no-op; a Put with
// the same key but a different payload is refused with reason
// "rcos.pae.cache|content-addressed-conflict".
//
// Reason-trace Ns = "rcos.pae.cache".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Collections.Concurrent;
using System.Numerics;

public sealed class InMemoryAssetCache : IAssetCache
{
    public const string Ns = "rcos.pae.cache";

    private readonly ConcurrentDictionary<string, CachedRow> _rows = new(StringComparer.Ordinal);
    private readonly BigInteger _eExp;
    private readonly BigInteger _n;

    public InMemoryAssetCache(BigInteger eExp, BigInteger n)
    {
        _eExp = eExp;
        _n = n;
    }

    public EngineEmission? TryGet(string requestHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(requestHashBlake2b)) return null;
        if (!_rows.TryGetValue(requestHashBlake2b, out var row)) return null;

        // Defensive cross-check: the cached manifest must still bind
        // to the key. A row whose stored RequestHashBlake2b drifted
        // away from the key it is filed under is structurally tampered.
        if (!string.Equals(row.Emission.Manifest.RequestHashBlake2b,
                           requestHashBlake2b,
                           StringComparison.Ordinal))
        {
            _rows.TryRemove(requestHashBlake2b, out _);
            return null;
        }

        if (!AssetRequestSigner.Verify(row.Request, _eExp, _n) ||
            !AssetManifestSigner.Verify(row.Emission.Manifest, _eExp, _n))
        {
            _rows.TryRemove(requestHashBlake2b, out _);
            return null;
        }

        return row.Emission;
    }

    public void Put(AssetRequest signedRequest, EngineEmission emission)
    {
        ArgumentNullException.ThrowIfNull(signedRequest);
        ArgumentNullException.ThrowIfNull(emission);

        if (string.IsNullOrWhiteSpace(signedRequest.RequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-hash-empty"));

        if (!string.Equals(emission.Manifest.RequestHashBlake2b,
                           signedRequest.RequestHashBlake2b,
                           StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("manifest-request-hash-mismatch"));

        if (!AssetRequestSigner.Verify(signedRequest, _eExp, _n))
            throw new InvalidOperationException(Reason("request-unverified"));
        if (!AssetManifestSigner.Verify(emission.Manifest, _eExp, _n))
            throw new InvalidOperationException(Reason("manifest-unverified"));

        var fresh = new CachedRow(signedRequest, emission);
        _rows.AddOrUpdate(
            signedRequest.RequestHashBlake2b,
            _ => fresh,
            (_, existing) =>
            {
                // Content-addressed: identical payload is a no-op;
                // any drift on script or manifest hash is a refusal.
                if (!string.Equals(existing.Emission.Manifest.ManifestHashBlake2b,
                                   fresh.Emission.Manifest.ManifestHashBlake2b,
                                   StringComparison.Ordinal) ||
                    !string.Equals(existing.Emission.PythonScript,
                                   fresh.Emission.PythonScript,
                                   StringComparison.Ordinal))
                    throw new InvalidOperationException(Reason("content-addressed-conflict"));
                return existing;
            });
    }

    public int Count => _rows.Count;

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private sealed record CachedRow(AssetRequest Request, EngineEmission Emission);
}
