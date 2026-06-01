// Bharat Cinema OS · N11 sub-step N11.7 · BpfReader.
//
// Pure-static. Verify signature + return UNSIGNED refusal on fail.
// LookupTile returns CSV for an (x,y) sample coordinate.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace SharedLibrary.Intelligence.Bpf.V1.Container;

public static class BpfReader
{
    public const string Ns = "cinema.bpf.reader";

    public static (bool Verified, BpfRefusalRecord? Refusal) Verify(
        BpfIntermediate intermediate,
        BigInteger      eExp,
        BigInteger      n)
    {
        ArgumentNullException.ThrowIfNull(intermediate);

        if (string.IsNullOrEmpty(intermediate.BundleHashBlake2b))
        {
            return (false, BpfRefusalRecordSigner.Assemble(
                intermediateRefName: intermediate.LayerName,
                refusalReason:       "intermediate-bundle-hash-empty"));
        }

        if (!BpfIntermediateSigner.Verify(intermediate, eExp, n))
        {
            return (false, BpfRefusalRecordSigner.Assemble(
                intermediateRefName: intermediate.LayerName,
                refusalReason:       "signature-verify-failed"));
        }

        return (true, null);
    }

    public static string LookupTile(
        IReadOnlyList<ReasonTraceTile> tiles,
        int                            x,
        int                            y)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (x < 0) throw new InvalidOperationException(Reason("lookup-x-negative"));
        if (y < 0) throw new InvalidOperationException(Reason("lookup-y-negative"));

        var tileX = x / BpfTileGrid.TileWidth;
        var tileY = y / BpfTileGrid.TileHeight;
        for (var i = 0; i < tiles.Count; i++)
        {
            var t = tiles[i];
            if (t.TileX == tileX && t.TileY == tileY)
                return t.ReasonNamespacesCsv ?? "";
        }
        throw new InvalidOperationException(Reason("tile-not-found"));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
