// Bharat Cinema OS · N11 sub-step N11.6 · BpfWriter.
//
// Pure-static deterministic writer. Hashes intensity samples and
// reason-trace tiles, returns UNSIGNED BpfIntermediate.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bpf.V1.Container;

public static class BpfWriter
{
    public const string Ns = "cinema.bpf.writer";

    public static BpfIntermediate Assemble(
        string                            layerName,
        int                               width,
        int                               height,
        int                               channelCount,
        float[]                           intensitySamples,
        IReadOnlyList<ReasonTraceTile>    tiles,
        ProvenanceClaim                   signedClaim)
    {
        if (string.IsNullOrWhiteSpace(layerName)) throw new InvalidOperationException(Reason("layer-name-empty"));
        if (width  <= 0)        throw new InvalidOperationException(Reason("width-non-positive"));
        if (height <= 0)        throw new InvalidOperationException(Reason("height-non-positive"));
        if (channelCount <= 0)  throw new InvalidOperationException(Reason("channel-count-non-positive"));
        ArgumentNullException.ThrowIfNull(intensitySamples);
        ArgumentNullException.ThrowIfNull(tiles);
        ArgumentNullException.ThrowIfNull(signedClaim);

        var expectedSampleCount = (long)width * height * channelCount;
        if (intensitySamples.LongLength != expectedSampleCount)
            throw new InvalidOperationException(Reason("intensity-samples-length-mismatch"));

        if (string.IsNullOrEmpty(signedClaim.ClaimHashBlake2b) || string.IsNullOrEmpty(signedClaim.SignatureHex))
            throw new InvalidOperationException(Reason("claim-unsigned"));

        if (!BpfTileGrid.IsCoveringGrid(tiles, width, height))
            throw new InvalidOperationException(Reason("tiles-not-covering-grid"));

        var intensityHash = HashIntensitySamples(intensitySamples);
        var traceHash     = HashReasonTraceBlock(tiles);

        var cols = BpfTileGrid.ColumnCount(width);
        var rows = BpfTileGrid.RowCount(height);

        return BpfIntermediateSigner.Assemble(
            layerName:                    layerName,
            width:                        width,
            height:                       height,
            channelCount:                 channelCount,
            tileColumnCount:              cols,
            tileRowCount:                 rows,
            intensitySamplesHashBlake2b:  intensityHash,
            reasonTraceBlockHashBlake2b:  traceHash,
            provenanceClaimHashBlake2b:   signedClaim.ClaimHashBlake2b);
    }

    public static string HashIntensitySamples(float[] samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var bytes = new byte[samples.Length * 4];
        for (var i = 0; i < samples.Length; i++)
        {
            var bits = BitConverter.SingleToInt32Bits(samples[i]);
            // Little-endian per locked plan.
            bytes[i * 4 + 0] = (byte)( bits        & 0xFF);
            bytes[i * 4 + 1] = (byte)((bits >>  8) & 0xFF);
            bytes[i * 4 + 2] = (byte)((bits >> 16) & 0xFF);
            bytes[i * 4 + 3] = (byte)((bits >> 24) & 0xFF);
        }
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    public static string HashReasonTraceBlock(IReadOnlyList<ReasonTraceTile> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        var ordered = tiles
            .OrderBy(t => t.TileY)
            .ThenBy(t => t.TileX)
            .ToArray();

        using var ms = new MemoryStream();
        for (var i = 0; i < ordered.Length; i++)
        {
            var t = ordered[i];
            WriteBE4(ms, t.TileX);
            WriteBE4(ms, t.TileY);
            var csv = t.ReasonNamespacesCsv ?? "";
            WriteBE4(ms, csv.Length);
            for (var c = 0; c < csv.Length; c++) ms.WriteByte((byte)csv[c]);
            ms.WriteByte(0x00);
        }
        return Convert.ToHexString(Blake2bHash.Hash(ms.ToArray(), 32).Digest);
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
