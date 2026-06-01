// Bharat Cinema OS · TASK_LIVED_STATE_OBSERVER_CORE Stage-1 closer.
//
// Tier 3.1 BE-17 shipped single-observer LivedState evolution +
// transition signing. Remaining gap per task: "multi-observer
// ensemble + cross-observer divergence sweep". This primitive
// closes it.
//
// Closed-form ensemble:
//   - N ≥ 2 distinct observers (each a `LivedState`), strictly
//     ordinal-ascending by ObserverId (refuses duplicates).
//   - Pairwise L1 distance computed across all (i<j) pairs.
//   - EnsembleMeanL1Divergence = mean of pairwise L1s.
//   - EnsembleMaxL1Divergence  = max  of pairwise L1s.
//   - SignedDivergenceClass: {coherent|divergent|fragmented}
//       coherent   ⇐  Max < CoherentCeiling (0.30)
//       divergent  ⇐  CoherentCeiling ≤ Max < FragmentedCeiling (0.80)
//       fragmented ⇐  Max ≥ FragmentedCeiling
//
// Ns: cinema.observer.ensemble
// Pure-static, deterministic, RSA-signed. Fail-closed on duplicate
// observer IDs, observers out-of-range, single-observer ensemble
// (no divergence meaning), NaN/Inf channels.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Observer.V1.Evolution;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Observer.V1.Ensemble;

public sealed record ObserverSnapshot(
    string ObserverId,
    LivedState State)
{
    public const string SchemaTag = "cinema.observer.ensemble.snapshot.v1";
}

public sealed record EnsembleDivergenceReceipt(
    string Schema,
    long FrameIndex,
    int ObserverCount,
    double EnsembleMeanL1Divergence,
    double EnsembleMaxL1Divergence,
    int MaxPairLeftIndex,
    int MaxPairRightIndex,
    string DivergenceClassTag,
    int DivergenceClassOrdinal,
    string ObservationsMerkleBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.observer.ensemble.divergence.v1";
    public const int MinObserverCount = 2;
    public const double CoherentCeiling = 0.30;
    public const double FragmentedCeiling = 0.80;
    // L1 distance max for 7-channel [0,1] bounded vectors is 7.0
    public const double TheoreticalMaxL1 = 7.0;
}

public enum EnsembleDivergenceClass
{
    Coherent = 1,
    Divergent = 2,
    Fragmented = 3,
}

public static class LivedStateEnsembleAggregator
{
    public const string Ns = "cinema.observer.ensemble";

    public static EnsembleDivergenceReceipt Aggregate(
        long frameIndex,
        ImmutableArray<ObserverSnapshot> observers,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (frameIndex < 0)
            throw new InvalidOperationException(Reason("frame-negative"));
        if (observers.IsDefault || observers.Length < EnsembleDivergenceReceipt.MinObserverCount)
            throw new InvalidOperationException(Reason("observer-count-too-low"));

        // Validate each snapshot
        foreach (var o in observers)
        {
            if (o is null) throw new InvalidOperationException(Reason("snapshot-null"));
            if (string.IsNullOrWhiteSpace(o.ObserverId))
                throw new InvalidOperationException(Reason("observer-id-empty"));
            if (o.State is null)
                throw new InvalidOperationException(Reason("state-null"));
            if (!o.State.InRange())
                throw new InvalidOperationException(Reason("state-channel-out-of-range"));
            foreach (var v in o.State.AsArray())
            {
                if (double.IsNaN(v) || double.IsInfinity(v))
                    throw new InvalidOperationException(Reason("state-channel-non-finite"));
            }
        }

        // Sort strictly ordinal-ascending by ObserverId; refuse duplicates.
        var sorted = observers.OrderBy(o => o.ObserverId, StringComparer.Ordinal).ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].ObserverId, sorted[i].ObserverId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("observer-id-duplicate"));
        }

        var (mean, max, li, ri) = ComputePairwise(sorted);
        var cls = Classify(max);
        var merkle = ComputeObservationsMerkle(sorted);

        var draft = new EnsembleDivergenceReceipt(
            Schema: EnsembleDivergenceReceipt.SchemaTag,
            FrameIndex: frameIndex,
            ObserverCount: sorted.Length,
            EnsembleMeanL1Divergence: mean,
            EnsembleMaxL1Divergence: max,
            MaxPairLeftIndex: li,
            MaxPairRightIndex: ri,
            DivergenceClassTag: ClassTag(cls),
            DivergenceClassOrdinal: (int)cls,
            ObservationsMerkleBlake2b: merkle,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(
        EnsembleDivergenceReceipt r,
        ImmutableArray<ObserverSnapshot> observers,
        BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != EnsembleDivergenceReceipt.SchemaTag) return false;
        if (r.FrameIndex < 0) return false;
        if (observers.IsDefault || observers.Length != r.ObserverCount) return false;
        if (r.ObserverCount < EnsembleDivergenceReceipt.MinObserverCount) return false;
        if (string.IsNullOrEmpty(r.ObservationsMerkleBlake2b)) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        var sorted = observers.OrderBy(o => o.ObserverId, StringComparer.Ordinal).ToImmutableArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            if (string.Equals(sorted[i - 1].ObserverId, sorted[i].ObserverId, StringComparison.Ordinal))
                return false;
        }
        foreach (var o in sorted)
        {
            if (o is null || o.State is null || !o.State.InRange()) return false;
        }

        var merkle = ComputeObservationsMerkle(sorted);
        if (!string.Equals(merkle, r.ObservationsMerkleBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var (mean, max, li, ri) = ComputePairwise(sorted);
        if (Math.Abs(mean - r.EnsembleMeanL1Divergence) > 1e-12) return false;
        if (Math.Abs(max - r.EnsembleMaxL1Divergence) > 1e-12) return false;
        if (li != r.MaxPairLeftIndex || ri != r.MaxPairRightIndex) return false;
        var cls = Classify(max);
        if ((int)cls != r.DivergenceClassOrdinal) return false;
        if (ClassTag(cls) != r.DivergenceClassTag) return false;

        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static (double Mean, double Max, int LeftIdx, int RightIdx) ComputePairwise(
        ImmutableArray<ObserverSnapshot> sorted)
    {
        var pairs = (sorted.Length * (sorted.Length - 1)) / 2;
        var sum = 0.0;
        var max = -1.0;
        int lmax = 0, rmax = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            for (int j = i + 1; j < sorted.Length; j++)
            {
                var dist = LivedStateEvolutionEngine.L1Distance(sorted[i].State, sorted[j].State);
                sum += dist;
                if (dist > max)
                {
                    max = dist;
                    lmax = i;
                    rmax = j;
                }
            }
        }
        var mean = sum / pairs;
        if (max < 0) max = 0.0; // safety: should never trigger since N≥2
        return (mean, max, lmax, rmax);
    }

    private static EnsembleDivergenceClass Classify(double max)
    {
        if (max < EnsembleDivergenceReceipt.CoherentCeiling) return EnsembleDivergenceClass.Coherent;
        if (max < EnsembleDivergenceReceipt.FragmentedCeiling) return EnsembleDivergenceClass.Divergent;
        return EnsembleDivergenceClass.Fragmented;
    }

    private static string ClassTag(EnsembleDivergenceClass c) => c switch
    {
        EnsembleDivergenceClass.Coherent => "coherent",
        EnsembleDivergenceClass.Divergent => "divergent",
        EnsembleDivergenceClass.Fragmented => "fragmented",
        _ => "coherent",
    };

    private static string ComputeObservationsMerkle(ImmutableArray<ObserverSnapshot> sorted)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartArray();
            foreach (var o in sorted)
            {
                w.WriteStartObject();
                w.WriteString("observerId", o.ObserverId);
                w.WriteStartArray("state");
                foreach (var v in o.State.AsArray())
                    w.WriteStringValue(v.ToString("F17", CultureInfo.InvariantCulture));
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
        var h = Blake2bHash.Hash(ms.ToArray(), 32);
        return Convert.ToHexString(h.Digest);
    }

    private static EnsembleDivergenceReceipt Sign(EnsembleDivergenceReceipt r, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(EnsembleDivergenceReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteNumber("frame", stripped.FrameIndex);
            w.WriteNumber("count", stripped.ObserverCount);
            w.WriteString("mean", stripped.EnsembleMeanL1Divergence.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("max", stripped.EnsembleMaxL1Divergence.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteNumber("maxLeft", stripped.MaxPairLeftIndex);
            w.WriteNumber("maxRight", stripped.MaxPairRightIndex);
            w.WriteString("classTag", stripped.DivergenceClassTag);
            w.WriteNumber("classOrd", stripped.DivergenceClassOrdinal);
            w.WriteString("merkle", stripped.ObservationsMerkleBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
