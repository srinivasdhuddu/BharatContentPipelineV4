// Bharat Cinema OS - Phase F. Possibility explorer.
// Pure-static. Given a base tensor, generates N deterministic
// perturbation variants, derives the full motion + attention +
// motif + critique chain for each, scores by the mean of the four
// CritiqueReport scalars, and picks the highest-scoring variant
// (verdict preferred; ties broken by lower index). All variants
// are signed and archived in a PossibilityBundle. Reason-trace
// cinema.myth.possibility. Charter fixture signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Cinema.V1.Reflection;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;

public static class PossibilityExplorer
{
    public const string Ns = "cinema.myth.possibility";

    /// <summary>
    /// Generate <paramref name="variantCount"/> deterministic tensor
    /// variants and pick the best by critique aggregate score.
    /// Variant 0 is the canonical base tensor (no perturbation).
    /// Variants 1..N-1 perturb each ENS axis by a Blake2b-derived
    /// delta in [-0.25, +0.25] seeded by (motifSeed, variantIndex,
    /// axisIndex). Score = mean of the four CritiqueReport scalars.
    /// </summary>
    public static PossibilityBundle Explore(
        CinemaOsRequest request,
        EnsEmotionalTensor baseTensor,
        UpcPerformancePlanReceipt plan,
        ReadOnlySpan<byte> frameBytes,
        string shotId,
        string embodimentId,
        ArchetypeKind archetype,
        int motifSeed,
        int variantCount,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(baseTensor);
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))   throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(baseTensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b))         throw new InvalidOperationException(Reason("plan-unsigned"));
        if (frameBytes.Length == 0) throw new InvalidOperationException(Reason("frames-empty"));
        if (variantCount < PossibilityBundle.MinVariants || variantCount > PossibilityBundle.MaxVariants)
            throw new InvalidOperationException(Reason("variant-count-out-of-range"));

        byte[] frames = frameBytes.ToArray();
        var builder = ImmutableArray.CreateBuilder<PossibilityVariant>(variantCount);

        int bestIdx = 0;
        double bestScore = -1.0;
        bool bestVerdict = false;
        string bestTensorHash = baseTensor.TensorHashBlake2b;

        for (int i = 0; i < variantCount; i++)
        {
            EnsEmotionalTensor tensor = i == 0
                ? baseTensor
                : PerturbAndSign(baseTensor, motifSeed, i, d, eExp, n);

            var critique = DeriveCritique(
                request, tensor, plan, frames, shotId, embodimentId, archetype, motifSeed, d, eExp, n);

            double score = (critique.EmotionalContinuity
                          + critique.PacingFatigue
                          + critique.SymbolicCoherence
                          + critique.AttentionDrift) / 4.0;

            builder.Add(new PossibilityVariant(
                VariantIndex: i,
                TensorHashBlake2b: tensor.TensorHashBlake2b,
                CritiqueHashBlake2b: critique.CritiqueHashBlake2b,
                AggregateScore: score,
                Verdict: critique.Verdict));

            // Selection: verdict=true beats verdict=false; otherwise
            // higher score wins; ties broken by lower index (i.e.
            // strict greater-than).
            bool better;
            if (critique.Verdict && !bestVerdict)         better = true;
            else if (!critique.Verdict && bestVerdict)    better = false;
            else                                          better = score > bestScore;

            if (better)
            {
                bestIdx = i;
                bestScore = score;
                bestVerdict = critique.Verdict;
                bestTensorHash = tensor.TensorHashBlake2b;
            }
        }

        var variants = builder.ToImmutable();
        string bundleHashHex = HashBundleContent(request, baseTensor, variants);

        var draft = new PossibilityBundle(
            Schema: PossibilityBundle.SchemaTag,
            JobId: request.JobId,
            VariantCount: variantCount,
            BestVariantIndex: bestIdx,
            BestAggregateScore: bestScore,
            BestVerdict: bestVerdict,
            Variants: variants,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            SourceTensorHashBlake2b: baseTensor.TensorHashBlake2b,
            BestTensorHashBlake2b: bestTensorHash,
            BundleHashBlake2b: bundleHashHex,
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    private static EnsEmotionalTensor PerturbAndSign(
        EnsEmotionalTensor baseTensor, int motifSeed, int variantIndex,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        // 8 axes, each perturbation in [-0.25, +0.25] driven by
        // Blake2b(motifSeed | variantIndex | axisIndex).
        double[] axes = new[]
        {
            baseTensor.Tension, baseTensor.Divinity, baseTensor.Grief, baseTensor.Intimacy,
            baseTensor.Awe, baseTensor.Fear, baseTensor.Hope, baseTensor.WarPressure,
        };
        for (int axis = 0; axis < 8; axis++)
        {
            double delta = AxisDelta(motifSeed, variantIndex, axis);
            axes[axis] = Clamp01(axes[axis] + delta);
        }
        var draft = EnsEmotionalTensorSigner.Assemble(
            baseTensor.BeatId, axes[0], axes[1], axes[2], axes[3], axes[4], axes[5], axes[6], axes[7]);
        return EnsEmotionalTensorSigner.Sign(draft, d, eExp, n);
    }

    private static double AxisDelta(int motifSeed, int variantIndex, int axis)
    {
        var payload = Encoding.UTF8.GetBytes(
            $"phase-f|seed={motifSeed}|variant={variantIndex}|axis={axis}");
        var h = Blake2bHash.Hash(payload, 32).Digest;
        // First 8 bytes -> ulong -> double in [0, 1) -> map to [-0.25, +0.25].
        ulong raw = BitConverter.ToUInt64(h, 0);
        double u = (raw / (double)ulong.MaxValue);
        return (u - 0.5) * 0.5;
    }

    private static CritiqueReport DeriveCritique(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        byte[] frames,
        string shotId,
        string embodimentId,
        ArchetypeKind archetype,
        int motifSeed,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var motion = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(request, tensor, plan, shotId, embodimentId, archetype),
            d, eExp, n);
        var attention = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(request, tensor, plan, shotId),
            d, eExp, n);
        var motif = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, embodimentId, archetype.ToString(), motifSeed),
            d, eExp, n);
        return ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, tensor, motion, attention, motif, frames),
            d, eExp, n);
    }

    private static string HashBundleContent(
        CinemaOsRequest request, EnsEmotionalTensor baseTensor, ImmutableArray<PossibilityVariant> variants)
    {
        var sb = new StringBuilder();
        sb.Append(request.RequestHashBlake2b);
        sb.Append('|');
        sb.Append(baseTensor.TensorHashBlake2b);
        foreach (var v in variants)
        {
            sb.Append('|');
            sb.Append(v.VariantIndex.ToString(CultureInfo.InvariantCulture));
            sb.Append('@');
            sb.Append(v.TensorHashBlake2b);
            sb.Append('#');
            sb.Append(v.CritiqueHashBlake2b);
        }
        var hash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJson(PossibilityBundle r)
    {
        var stripped = r with { SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static PossibilityBundle Sign(PossibilityBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(PossibilityBundle r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
