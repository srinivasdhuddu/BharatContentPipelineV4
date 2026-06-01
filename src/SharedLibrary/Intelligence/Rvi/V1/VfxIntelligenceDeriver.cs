// Bharat Cinema OS - Epic G4. RVI VFX-intelligence deriver.
// Pure-static. Wraps the existing RviVfxSigner.Assemble math into
// a cross-bound entry point: validates request + tensor + plan
// signatures + plan<->tensor coherence + 64-hex motifHash, then
// applies a deterministic (planHash, motifHash)-keyed perturbation
// to every VFX axis so cues respond to motif AND the upstream
// plan (the substitution-debt D4 root cause: UPC consumed an
// arbitrary placeholder 64-hex string in the vfxCuesHash slot).
// Story / nativity tags flow from the signed request. Reason-trace
// cinema.rvi.vfx. Retires substitution debt D4 (RVI placeholder).
// Charter rule 12: no silent fallback - every binding failure
// throws with the namespace echoed in the reason.
//
// Coupling: per-axis delta in [-0.10, +0.10] derived from
// Blake2b-256("cinema.rvi.vfx|" + planHash + "|" + motifHash +
// "|" + axisIndex)[0..8] mapped through ulong->double->signed
// unit. Determinism: same (tensor, plan, motif) yields the same
// VFX receipt. Reactivity proven by test:
//   - different plan hash -> different SignatureHex;
//   - different motif hash -> different SignatureHex;
//   - ENS still dominant (divinity+awe sweep moves aura strictly).

using System;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rvi.V1;

public static class VfxIntelligenceDeriver
{
    public const string Ns = "cinema.rvi.vfx";

    /// <summary>
    /// Derive an unsigned <see cref="RviVfxReceipt"/> from a signed
    /// (request, tensor, plan) tuple plus a motifHash. All three
    /// receipts must be signed and mutually consistent
    /// (plan.BeatId == tensor.BeatId, plan.SourceTensorHashBlake2b
    /// == tensor.TensorHashBlake2b). motifHash MUST be a 64-char
    /// hex string (Blake2b-256 shape). Story / nativity axis tags
    /// flow from the signed request. The receipt returned is
    /// unsigned; caller signs via <see cref="RviVfxSigner.Sign"/>.
    /// </summary>
    public static RviVfxReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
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
        if (string.IsNullOrEmpty(motifHash))
            throw new InvalidOperationException(Reason("motif-hash-empty"));
        if (motifHash.Length != 64 || !IsHex(motifHash))
            throw new InvalidOperationException(Reason("motif-hash-not-64hex"));

        var storyTag = request.StoryCategory.ToString();
        var nativityTag = request.NativityLane.ToString();

        var baseReceipt = RviVfxSigner.Assemble(tensor, storyTag, nativityTag);

        var aura = Clamp(baseReceipt.AuraIntensity + CoupledDelta(plan.PlanHashBlake2b, motifHash, 0));
        var particles = Clamp(baseReceipt.ParticleEmission + CoupledDelta(plan.PlanHashBlake2b, motifHash, 1));
        var volumetric = Clamp(baseReceipt.VolumetricEnergy + CoupledDelta(plan.PlanHashBlake2b, motifHash, 2));
        var destruction = Clamp(baseReceipt.DestructionIntensity + CoupledDelta(plan.PlanHashBlake2b, motifHash, 3));

        return baseReceipt with
        {
            AuraIntensity = aura,
            ParticleEmission = particles,
            VolumetricEnergy = volumetric,
            DestructionIntensity = destruction,
        };
    }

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
