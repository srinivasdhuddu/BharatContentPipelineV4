// Bharat Cinema OS · N12 sub-step N12.5 · RasSamplePlanner.
//
// Pure-static deterministic sample-dispatch planner. Same
// (signed map, seed, budget, shotRef) ⇒ byte-identical
// DispatchHash + ReasonTraceCsv (G-RAS1).
//
// Per step k:
//   digest = Blake2b(mapHashAscii || 0x00 || seedBE8 || stepBE4)
//   r      = first 8 bytes of digest, big-endian uint64, mod
//            totalWeight
//   cell   = CDF binary-search(r)
//   (sampleX, sampleY) = (cell % width, cell / width)
//
// DispatchHash = Blake2b over canonical concat of
//   (stepBE4 || sampleXBE4 || sampleYBE4) for k=0..N-1.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ras.V1.Sampler;

public static class RasSamplePlanner
{
    public const string Ns = "cinema.ras.planner";

    public static RasDispatchManifest Plan(
        AttentionImportanceMap signedMap,
        long                   seed,
        int                    totalBudgetSamples,
        int                    uniformBaselineSamples,
        string                 shotRef)
    {
        ArgumentNullException.ThrowIfNull(signedMap);

        if (string.IsNullOrEmpty(signedMap.MapHashBlake2b) || string.IsNullOrEmpty(signedMap.SignatureHex))
            throw new InvalidOperationException(Reason("map-unsigned"));
        if (totalBudgetSamples     <= 0) throw new InvalidOperationException(Reason("total-budget-non-positive"));
        if (uniformBaselineSamples <= 0) throw new InvalidOperationException(Reason("uniform-baseline-non-positive"));
        if (string.IsNullOrWhiteSpace(shotRef)) throw new InvalidOperationException(Reason("shot-ref-empty"));

        // Build CDF over weights.
        var parts = signedMap.WeightsBp16Csv.Split(',');
        var cdf   = new long[parts.Length];
        long acc  = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            var bp = int.Parse(parts[i], CultureInfo.InvariantCulture);
            acc += bp;
            cdf[i] = acc;
        }
        var totalWeight = acc; // > 0 because AttentionImportanceMapSigner refuses all-zero.

        // Derive dispatch steps.
        var w = signedMap.Width;
        var steps = new List<RasSampleStep>(totalBudgetSamples);
        var mapHashAscii = signedMap.MapHashBlake2b;
        for (var k = 0; k < totalBudgetSamples; k++)
        {
            var digest = DeriveStepDigest(mapHashAscii, seed, k);
            // First 8 bytes big-endian uint64.
            var r = ((ulong)digest[0] << 56) | ((ulong)digest[1] << 48)
                  | ((ulong)digest[2] << 40) | ((ulong)digest[3] << 32)
                  | ((ulong)digest[4] << 24) | ((ulong)digest[5] << 16)
                  | ((ulong)digest[6] <<  8) |  (ulong)digest[7];
            var draw = (long)(r % (ulong)totalWeight);
            var cell = BinarySearchCdf(cdf, draw);
            steps.Add(new RasSampleStep(k, cell % w, cell / w));
        }

        // DispatchHash over canonical concat.
        using var dispatchMs = new MemoryStream();
        for (var k = 0; k < steps.Count; k++)
        {
            WriteBE4(dispatchMs, steps[k].StepIndex);
            WriteBE4(dispatchMs, steps[k].SampleX);
            WriteBE4(dispatchMs, steps[k].SampleY);
        }
        var dispatchHash = Convert.ToHexString(Blake2bHash.Hash(dispatchMs.ToArray(), 32).Digest);

        // Peak.
        var (px, py, _) = AttentionImportanceMapSigner.ArgmaxCell(signedMap);

        // ReasonTraceCsv carries the three G-RAS3 keys.
        var budgetPct = (int)Math.Round(100.0 * totalBudgetSamples / uniformBaselineSamples);
        var reason =
            $"ras-weight-map-hash={signedMap.MapHashBlake2b};" +
            $"ras-budget-pct={budgetPct.ToString(CultureInfo.InvariantCulture)};" +
            $"ras-attention-peak-xy={px.ToString(CultureInfo.InvariantCulture)},{py.ToString(CultureInfo.InvariantCulture)}";

        return RasDispatchManifestSigner.Assemble(
            shotRef:              shotRef,
            mapHashBlake2b:       signedMap.MapHashBlake2b,
            seed:                 seed,
            width:                signedMap.Width,
            height:               signedMap.Height,
            totalBudgetSamples:   totalBudgetSamples,
            attentionPeakX:       px,
            attentionPeakY:       py,
            reasonTraceCsv:       reason,
            dispatchHashBlake2b:  dispatchHash);
    }

    private static byte[] DeriveStepDigest(string mapHashAscii, long seed, int step)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < mapHashAscii.Length; i++) ms.WriteByte((byte)mapHashAscii[i]);
        ms.WriteByte(0x00);
        WriteBE8(ms, seed);
        WriteBE4(ms, step);
        return Blake2bHash.Hash(ms.ToArray(), 32).Digest;
    }

    private static int BinarySearchCdf(long[] cdf, long draw)
    {
        // Smallest i with cdf[i] > draw.
        int lo = 0, hi = cdf.Length - 1;
        while (lo < hi)
        {
            var mid = (lo + hi) >> 1;
            if (cdf[mid] > draw) hi = mid;
            else                 lo = mid + 1;
        }
        return lo;
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static void WriteBE8(MemoryStream ms, long v)
    {
        ms.WriteByte((byte)((v >> 56) & 0xFF));
        ms.WriteByte((byte)((v >> 48) & 0xFF));
        ms.WriteByte((byte)((v >> 40) & 0xFF));
        ms.WriteByte((byte)((v >> 32) & 0xFF));
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
