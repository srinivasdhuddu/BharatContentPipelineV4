// Bharat Cinema OS - Phase E. Regeneration loop.
// Pure-static. If critique verdict is false, mutate the ENS tensor
// along a counterfactual axis (the lowest-scoring critique axis) and
// re-run motion + camera + motif + critique downstream. Loop caps at
// RegenerationBundle.MaxIterations (3 per roadmap gate test).
// Reason-trace cinema.reflect.regen.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.Reflection;

public static class RegenerationLoop
{
    public const string Ns = "cinema.reflect.regen";

    /// <summary>
    /// Iterative regen. Each iteration: derive motion + attention +
    /// motif, build a critique, build an audience observation. If
    /// the critique passes (verdict=true) we stop; otherwise we
    /// mutate the tensor along the worst-scoring axis (CIL
    /// counterfactual) and retry until <see cref="RegenerationBundle.MaxIterations"/>.
    /// </summary>
    public static (RegenerationBundle bundle, EnsEmotionalTensor finalTensor, CritiqueReport finalCritique, AudienceObservationReceipt finalObservation)
        Run(
            CinemaOsRequest request,
            EnsEmotionalTensor initialTensor,
            UpcPerformancePlanReceipt plan,
            ReadOnlySpan<byte> frameBytes,
            string shotId,
            string embodimentId,
            ArchetypeKind archetype,
            int motifSeed,
            BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(initialTensor);
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))    throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(initialTensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b))           throw new InvalidOperationException(Reason("plan-unsigned"));
        if (frameBytes.Length == 0) throw new InvalidOperationException(Reason("frames-empty"));

        // Snapshot frame bytes once - the loop reuses them.
        byte[] frames = frameBytes.ToArray();

        EnsEmotionalTensor tensor = initialTensor;
        CritiqueReport critique = default!;
        AudienceObservationReceipt observation = default!;
        int iter = 0;
        bool converged = false;

        while (iter < RegenerationBundle.MaxIterations)
        {
            (critique, observation) = DeriveOneIteration(
                request, tensor, plan, frames, shotId, embodimentId, archetype, motifSeed, d, eExp, n);

            if (critique.Verdict)
            {
                converged = true;
                break;
            }

            iter++;
            if (iter >= RegenerationBundle.MaxIterations) break;

            tensor = Counterfactual(tensor, critique, d, eExp, n);
        }

        // Bundle hash = blake2b over the three child hashes concatenated.
        string bundleHashHex = HashBundle(critique.CritiqueHashBlake2b, observation.ObservationHashBlake2b, tensor.TensorHashBlake2b);

        var draft = new RegenerationBundle(
            Schema: RegenerationBundle.SchemaTag,
            JobId: request.JobId,
            RegenerationCount: iter,
            Converged: converged,
            FinalTensorHashBlake2b: tensor.TensorHashBlake2b,
            FinalCritiqueHashBlake2b: critique.CritiqueHashBlake2b,
            FinalObservationHashBlake2b: observation.ObservationHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            CritiqueBundleHashBlake2b: bundleHashHex,
            SignatureHex: "");

        var signed = SignBundle(draft, d, eExp, n);
        return (signed, tensor, critique, observation);
    }

    private static (CritiqueReport critique, AudienceObservationReceipt observation) DeriveOneIteration(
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
        var critique = ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, tensor, motion, attention, motif, frames),
            d, eExp, n);
        var observation = AudienceSimulator.Sign(
            AudienceSimulator.Observe(request, tensor, critique),
            d, eExp, n);
        return (critique, observation);
    }

    /// <summary>
    /// CIL counterfactual: nudge the tensor along the axis whose
    /// critique-component is lowest. Continuity -> grief down +
    /// intimacy up. Non-fatigue -> tension down + war down. Symbolic
    /// coherence -> divinity up. Anti-drift -> awe down (lens calms).
    /// Each nudge moves the relevant axis by 0.25 toward its
    /// "calmer" pole, then re-signs.
    /// </summary>
    private static EnsEmotionalTensor Counterfactual(
        EnsEmotionalTensor tensor,
        CritiqueReport critique,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        // Find lowest critique score; tie-break order is fixed.
        double a = critique.EmotionalContinuity;
        double b = critique.PacingFatigue;
        double c = critique.SymbolicCoherence;
        double e = critique.AttentionDrift;
        double worst = Math.Min(Math.Min(a, b), Math.Min(c, e));

        double tension = tensor.Tension, divinity = tensor.Divinity, grief = tensor.Grief, intimacy = tensor.Intimacy;
        double awe = tensor.Awe, fear = tensor.Fear, hope = tensor.Hope, war = tensor.WarPressure;

        if (worst == a)        { grief = Calm(grief - 0.25); intimacy = Push(intimacy + 0.25); }
        else if (worst == b)   { tension = Calm(tension - 0.25); war = Calm(war - 0.25); }
        else if (worst == c)   { divinity = Push(divinity + 0.25); }
        else /* worst == e */  { awe = Calm(awe - 0.25); fear = Calm(fear - 0.25); }

        var draft = EnsEmotionalTensorSigner.Assemble(
            tensor.BeatId, tension, divinity, grief, intimacy, awe, fear, hope, war);
        return EnsEmotionalTensorSigner.Sign(draft, d, eExp, n);
    }

    private static double Calm(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
    private static double Push(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    private static string HashBundle(string h1, string h2, string h3)
    {
        var payload = System.Text.Encoding.UTF8.GetBytes($"{h1}|{h2}|{h3}");
        var hash = Blake2bHash.Hash(payload, 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJson(RegenerationBundle r)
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

    public static RegenerationBundle SignBundle(RegenerationBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(RegenerationBundle r, BigInteger eExp, BigInteger n)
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

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
