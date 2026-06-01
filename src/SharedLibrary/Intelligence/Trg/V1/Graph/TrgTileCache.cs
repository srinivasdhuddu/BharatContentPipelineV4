// Bharat Cinema OS · N14 sub-step N14.5 · TrgTileCache.
//
// In-memory thread-safe cache of signed TrgTileSlice records,
// keyed by InputBundleHashBlake2b. NOT disk-backed (honest "not
// done"). Charter Rule 12 — surrogate substrate only.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Trg.V1.Graph;

public sealed class TrgTileCache
{
    public const string Ns = "cinema.trg.cache";

    private readonly object                            _gate = new();
    private readonly Dictionary<string, TrgTileSlice>  _map  = new(StringComparer.OrdinalIgnoreCase);

    public int Count
    {
        get { lock (_gate) return _map.Count; }
    }

    public bool TryGet(string inputBundleHashBlake2b, out TrgTileSlice? slice)
    {
        slice = null;
        if (string.IsNullOrEmpty(inputBundleHashBlake2b)) return false;
        lock (_gate)
        {
            if (_map.TryGetValue(inputBundleHashBlake2b, out var hit))
            {
                slice = hit;
                return true;
            }
            return false;
        }
    }

    public void Put(TrgTileSlice slice)
    {
        ArgumentNullException.ThrowIfNull(slice);
        if (string.IsNullOrEmpty(slice.InputBundleHashBlake2b))
            throw new InvalidOperationException(Reason("input-bundle-hash-empty"));
        if (string.IsNullOrEmpty(slice.SliceHashBlake2b) || string.IsNullOrEmpty(slice.SignatureHex))
            throw new InvalidOperationException(Reason("slice-unsigned"));

        lock (_gate)
        {
            if (_map.TryGetValue(slice.InputBundleHashBlake2b, out var existing))
            {
                if (!string.Equals(existing.SliceHashBlake2b, slice.SliceHashBlake2b, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Reason("slice-binding-mismatch"));
                return; // idempotent
            }
            _map[slice.InputBundleHashBlake2b] = slice;
        }
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
