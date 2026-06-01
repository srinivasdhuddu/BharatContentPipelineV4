// RCOS-L7.5 (KAN-365) — Cinematic Multiverse Explorer kernel.
//
// Generate N branching variants (5..20) of a single beat:
//   child_i_seed = Blake2b("cinema.rcos.multiverse.seed:{parent}|{beat}|{i}")
//   bundle_i     = DeterministicErseProposer.BuildAndSign(jobId, beat, child_i_seed)
//
// Score each variant on three deterministic axes:
//   emotion: Blake2b("cinema.rcos.multiverse.score.emotion:{child}|{beat}") -> 0..1000
//   pacing : bundle's Pacing-axis proposal ScoreThousandths (real signal
//            from E49 axis output).
//   balance: 1000 - stdev(four-axis scores) clamped to [0..1000].
//            "How evenly distributed are the four E49 axis scores?"
// aggregate: (emotion + pacing + balance) / 3.
//
// Selection: argmax aggregate; tie-break by lowest VariantIndex.
// Output: signed MultiverseSelectionBundle (RSA charter triple).
//
// Pure static. No clock. No randomness. Reason-trace cinema.rcos.multiverse.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Erse.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Multiverse.V1;

public static class CinematicMultiverseExplorer
{
    public const string Ns = "cinema.rcos.multiverse";

    /// <summary>Fixed UTC stamp so re-runs are byte-equal.</summary>
    public const string FixedUtcIso = "2026-05-12T12:00:00Z";

    public static MultiverseSelectionBundle Explore(
        string jobId,
        int beatIndex,
        string parentSeedHashBlake2b,
        int variantCount,
        BigInteger d, BigInteger eExp, BigInteger n,
        string? exploredAtUtcIso = null)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new ArgumentException($"{Ns}|jobId-empty", nameof(jobId));
        if (beatIndex < 0) throw new ArgumentOutOfRangeException(nameof(beatIndex), $"{Ns}|beat-negative");
        if (string.IsNullOrWhiteSpace(parentSeedHashBlake2b))
            throw new ArgumentException($"{Ns}|parent-seed-empty", nameof(parentSeedHashBlake2b));
        if (variantCount < MultiverseSelectionBundle.MinVariantCount ||
            variantCount > MultiverseSelectionBundle.MaxVariantCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(variantCount),
                $"{Ns}|variant-count-out-of-charter-range:{variantCount}|min={MultiverseSelectionBundle.MinVariantCount}|max={MultiverseSelectionBundle.MaxVariantCount}");
        }

        var builder = ImmutableArray.CreateBuilder<MultiverseVariant>(variantCount);

        int bestIndex = -1;
        int bestAggregate = int.MinValue;

        for (int i = 0; i < variantCount; i++)
        {
            string childSeed = DeriveChildSeed(parentSeedHashBlake2b, beatIndex, i);
            var bundle = DeterministicErseProposer.BuildAndSign(
                jobId: jobId,
                beatIndex: beatIndex,
                seedHashBlake2b: childSeed,
                d: d, eExp: eExp, n: n);

            int emotion = EmotionScore(childSeed, beatIndex);
            int pacing = PacingFromBundle(bundle);
            int balance = BalanceFromBundle(bundle);
            int agg = (emotion + pacing + balance) / 3;

            var v = new MultiverseVariant(
                VariantIndex: i,
                ChildSeedHashBlake2b: childSeed,
                BundleHashBlake2b: bundle.BundleHashBlake2b,
                EmotionScoreThousandths: emotion,
                PacingScoreThousandths: pacing,
                BalanceScoreThousandths: balance,
                AggregateScoreThousandths: agg);
            builder.Add(v);

            // Selection rule: argmax aggregate, tie-break by lowest index
            // (which falls out naturally because we never replace on ties).
            if (agg > bestAggregate)
            {
                bestAggregate = agg;
                bestIndex = i;
            }
        }

        var variants = builder.MoveToImmutable();
        if (bestIndex < 0)
            throw new InvalidOperationException($"{Ns}|no-best-variant-found");

        var unsigned = MultiverseSelectionBundleSigner.Assemble(
            jobId: jobId,
            beatIndex: beatIndex,
            parentSeedHashBlake2b: parentSeedHashBlake2b,
            variants: variants,
            selectedVariantIndex: bestIndex,
            exploredAtUtcIso: exploredAtUtcIso ?? FixedUtcIso);
        return MultiverseSelectionBundleSigner.Sign(unsigned, d, eExp, n);
    }

    public static string DeriveChildSeed(string parentSeedHashBlake2b, int beatIndex, int variantIndex)
    {
        var material = Encoding.UTF8.GetBytes(string.Format(
            CultureInfo.InvariantCulture,
            "{0}.seed:{1}|{2}|{3}",
            Ns, parentSeedHashBlake2b, beatIndex, variantIndex));
        var h = Blake2bHash.Hash(material, 32);
        return Convert.ToHexString(h.Digest);
    }

    private static int EmotionScore(string childSeed, int beatIndex)
    {
        var material = Encoding.UTF8.GetBytes(string.Format(
            CultureInfo.InvariantCulture,
            "{0}.score.emotion:{1}|{2}",
            Ns, childSeed, beatIndex));
        var h = Blake2bHash.Hash(material, 32);
        int raw = ((h.Digest[0] << 8) | h.Digest[1]) & 0xFFFF;
        return (raw * 1000) / 0xFFFF;
    }

    private static int PacingFromBundle(ErseProposalBundle bundle)
    {
        // E49 axis order is canonical Pacing/Framing/Silence/Scoring;
        // ScoreThousandths is the real signal published by E49.
        foreach (var p in bundle.Proposals)
        {
            if (p.Axis == ErseVariantAxis.Pacing)
                return Clamp(p.ScoreThousandths);
        }
        throw new InvalidOperationException($"{Ns}|bundle-missing-pacing-axis");
    }

    private static int BalanceFromBundle(ErseProposalBundle bundle)
    {
        // Pull all four axis scores. Lower stdev = more balanced.
        // Map to 0..1000 where 1000 means perfectly even.
        Span<int> scores = stackalloc int[4];
        int n = 0;
        foreach (var p in bundle.Proposals)
        {
            if (n >= scores.Length) break;
            scores[n++] = Clamp(p.ScoreThousandths);
        }
        if (n != 4)
            throw new InvalidOperationException($"{Ns}|bundle-axis-count-not-4|n=" + n);

        long sum = 0;
        for (int i = 0; i < 4; i++) sum += scores[i];
        long mean = sum / 4;
        long var = 0;
        for (int i = 0; i < 4; i++)
        {
            long delta = scores[i] - mean;
            var += delta * delta;
        }
        var /= 4;
        // sqrt(var). Stay in integer-land — values ≤ 1000^2 = 1_000_000.
        long stdev = IntegerSqrt(var);
        long balance = 1000 - stdev;
        if (balance < 0) balance = 0;
        if (balance > 1000) balance = 1000;
        return (int)balance;
    }

    private static int Clamp(int v) => v < 0 ? 0 : v > 1000 ? 1000 : v;

    private static long IntegerSqrt(long v)
    {
        if (v < 0) return 0;
        if (v < 2) return v;
        long x = (long)Math.Sqrt(v);
        // One round of correction handles double-precision shave.
        while (x * x > v) x--;
        while ((x + 1) * (x + 1) <= v) x++;
        return x;
    }
}
