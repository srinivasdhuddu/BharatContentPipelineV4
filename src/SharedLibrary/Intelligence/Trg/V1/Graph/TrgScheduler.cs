// Bharat Cinema OS · N14 sub-step N14.6 · TrgScheduler.
//
// Pure-static dirty-tile dispatch planner. For each signed
// TileInputBundle, looks up its BundleHashBlake2b in cache: hit
// ⇒ Hits; miss ⇒ Dirty. NO actual renderer call (honest "not
// done"). Charter Rule 4 — deterministic over inputs.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Trg.V1.Graph;

public static class TrgScheduler
{
    public const string Ns = "cinema.trg.scheduler";

    public static (IReadOnlyList<TileInputBundle> Dirty, IReadOnlyList<TrgTileSlice> Hits) Plan(
        IReadOnlyList<TileInputBundle> signedBundles,
        TrgTileCache                   cache)
    {
        ArgumentNullException.ThrowIfNull(signedBundles);
        ArgumentNullException.ThrowIfNull(cache);

        var dirty = new List<TileInputBundle>();
        var hits  = new List<TrgTileSlice>();

        foreach (var b in signedBundles)
        {
            if (b is null || string.IsNullOrEmpty(b.BundleHashBlake2b) || string.IsNullOrEmpty(b.SignatureHex))
                throw new InvalidOperationException(Reason("bundle-unsigned"));

            if (cache.TryGet(b.BundleHashBlake2b, out var slice) && slice is not null)
                hits.Add(slice);
            else
                dirty.Add(b);
        }

        return (dirty, hits);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
