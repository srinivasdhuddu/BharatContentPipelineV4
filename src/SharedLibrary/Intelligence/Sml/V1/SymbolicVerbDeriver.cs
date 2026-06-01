// Bharat Cinema OS - Epic G5b. SML symbolic-verb-driven motion
// deriver. Pure-static. Wraps existing SmlMotionSigner.Assemble
// into a cross-bound entry point that:
//   1. validates request + tensor + plan signatures + plan<->tensor
//      coherence + 64-hex motifHash + non-empty embodimentId;
//   2. selects a symbolic verb (Ascent / Surrender / Threshold /
//      Return) by deterministic argmax over (divinity, grief,
//      tension, hope) from the signed ENS tensor;
//   3. maps verb -> archetype (Ascent/Return -> Hero, Threshold
//      -> Villain, Surrender -> Neutral);
//   4. composes shotId = "{tensor.BeatId}|{verb}" so the verb
//      is encoded into the signed motion receipt's identity;
//   5. delegates to SmlMotionSigner.Assemble for the archetype
//      defaults, then applies a deterministic (planHash,
//      motifHash)-keyed perturbation in [-0.10, +0.10] to every
//      motion axis so movement responds to plan AND motif.
// Retires substitution debt D6 (SML parameter-driven, not
// symbolic). Story-tag fidelity: verb is derived ONLY from
// signed tensor axes; archetype mapping is deterministic.
// Ns = cinema.sml.motion. Charter rule 12: no silent fallback.

using System;
using System.Text;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Sml.V1;

public enum SymbolicVerb
{
    Ascent = 0,
    Surrender = 1,
    Threshold = 2,
    Return = 3,
}

public static class SymbolicVerbDeriver
{
    public const string Ns = "cinema.sml.motion";

    /// <summary>
    /// Derive an unsigned <see cref="SmlMotionReceipt"/> from a
    /// signed (request, tensor, plan) tuple plus an embodimentId
    /// and 64-hex motifHash. Caller signs via
    /// <see cref="SmlMotionSigner.Sign"/>.
    /// </summary>
    public static SmlMotionReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        string embodimentId,
        string motifHash)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b))
            throw new InvalidOperationException(Reason("plan-unsigned"));
        if (!string.Equals(plan.BeatId, tensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("plan-beat-mismatch"));
        if (!string.Equals(plan.SourceTensorHashBlake2b, tensor.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("plan-tensor-hash-mismatch"));
        if (string.IsNullOrWhiteSpace(embodimentId))
            throw new InvalidOperationException(Reason("embodiment-id-empty"));
        if (string.IsNullOrEmpty(motifHash))
            throw new InvalidOperationException(Reason("motif-hash-empty"));
        if (motifHash.Length != 64 || !IsHex(motifHash))
            throw new InvalidOperationException(Reason("motif-hash-not-64hex"));

        var verb = SelectVerb(tensor);
        var archetype = MapArchetype(verb);
        var shotId = $"{tensor.BeatId}|{verb}";

        var baseReceipt = SmlMotionSigner.Assemble(shotId, embodimentId, archetype);

        var angular = Clamp(baseReceipt.AngularPathBias + CoupledDelta(plan.PlanHashBlake2b, motifHash, 0));
        var circular = Clamp(baseReceipt.CircularPathBias + CoupledDelta(plan.PlanHashBlake2b, motifHash, 1));
        var continuity = Clamp(baseReceipt.RhythmContinuity + CoupledDelta(plan.PlanHashBlake2b, motifHash, 2));
        var interruption = Clamp(baseReceipt.InterruptionFrequency + CoupledDelta(plan.PlanHashBlake2b, motifHash, 3));

        return baseReceipt with
        {
            AngularPathBias = angular,
            CircularPathBias = circular,
            RhythmContinuity = continuity,
            InterruptionFrequency = interruption,
        };
    }

    /// <summary>
    /// Deterministic argmax over (divinity, grief, tension, hope).
    /// Ties broken by enum order (Ascent &lt; Surrender &lt;
    /// Threshold &lt; Return). Public for test introspection.
    /// </summary>
    public static SymbolicVerb SelectVerb(EnsEmotionalTensor tensor)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        Span<double> scores = stackalloc double[4];
        scores[(int)SymbolicVerb.Ascent] = tensor.Divinity;
        scores[(int)SymbolicVerb.Surrender] = tensor.Grief;
        scores[(int)SymbolicVerb.Threshold] = tensor.Tension;
        scores[(int)SymbolicVerb.Return] = tensor.Hope;
        int best = 0;
        for (int i = 1; i < 4; i++) if (scores[i] > scores[best]) best = i;
        return (SymbolicVerb)best;
    }

    public static ArchetypeKind MapArchetype(SymbolicVerb verb) => verb switch
    {
        SymbolicVerb.Ascent => ArchetypeKind.Hero,
        SymbolicVerb.Return => ArchetypeKind.Hero,
        SymbolicVerb.Threshold => ArchetypeKind.Villain,
        SymbolicVerb.Surrender => ArchetypeKind.Neutral,
        _ => throw new InvalidOperationException(Reason("verb-unknown")),
    };

    private const double DeltaMagnitude = 0.10;

    private static double CoupledDelta(string planHash, string motifHash, int axisIndex)
    {
        var seed = $"{Ns}|{planHash}|{motifHash}|{axisIndex}";
        var bytes = Encoding.UTF8.GetBytes(seed);
        var hash = Blake2bHash.Hash(bytes, 32);
        ulong u = 0;
        for (int i = 0; i < 8; i++) u = (u << 8) | hash.Digest[i];
        double unit01 = u / (double)ulong.MaxValue;
        double signed = unit01 * 2.0 - 1.0;
        return signed * DeltaMagnitude;
    }

    private static double Clamp(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;

    private static bool IsHex(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!ok) return false;
        }
        return true;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
