// Bharat Cinema OS - Epic G3. ESP sound-physics deriver.
// Pure-static. Wraps the existing EspBgmSigner.Assemble math into
// a cross-bound entry point: validates request + tensor + plan +
// MEI environment signatures + plan<->tensor + env<->tensor
// coherence, then applies a deterministic (environmentHash,
// motifHash)-keyed perturbation to every ESP axis so the
// soundtrack genuinely responds to environment AND motif (the
// substitution-debt D3 root cause: ESP was direct-from-tensor and
// did not react to environment state). Story / nativity tags flow
// from the signed request - no free strings. Reason-trace
// cinema.esp.physics. Retires substitution debt D3 (ESP not
// coupled). Charter rule 12: no silent fallback - every binding
// failure throws with the namespace echoed in the reason.
//
// Coupling: per-axis delta in [-0.10, +0.10] derived from
// Blake2b-256("cinema.esp.physics|" + env.EnvironmentHashBlake2b +
// "|" + motifHash + "|" + axisIndex)[0..8] reinterpreted as
// unsigned-be int64 and mapped to the closed interval, then added
// to the base scalar before re-clamping. Determinism: same
// (tensor, env, motif) always yields the same ESP receipt.
// Reactivity proven by test:
//   - different env hash -> different SignatureHex;
//   - different motif hash -> different SignatureHex;
//   - ENS still dominant across an axis-full sweep.

using System;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Esp.V1;

public static class SoundPhysicsDeriver
{
    public const string Ns = "cinema.esp.physics";

    /// <summary>
    /// Derive an unsigned <see cref="EspBgmReceipt"/> from a signed
    /// (request, tensor, plan, meiEnv) tuple plus a motifHash. All
    /// four receipts must be signed and mutually consistent
    /// (plan.BeatId == tensor.BeatId, plan.SourceTensorHashBlake2b
    /// == tensor.TensorHashBlake2b, meiEnv.BeatId == tensor.BeatId,
    /// meiEnv.SourceTensorHashBlake2b == tensor.TensorHashBlake2b).
    /// motifHash MUST be a 64-char hex string (Blake2b-256 shape).
    /// Story / nativity axis tags flow from the signed request.
    /// The receipt returned is unsigned; the caller signs via
    /// <see cref="EspBgmSigner.Sign"/>.
    /// </summary>
    public static EspBgmReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        MeiEnvironmentReceipt meiEnv,
        string motifHash)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(meiEnv);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b))
            throw new InvalidOperationException(Reason("plan-unsigned"));
        if (string.IsNullOrEmpty(meiEnv.EnvironmentHashBlake2b))
            throw new InvalidOperationException(Reason("env-unsigned"));
        if (!string.Equals(plan.BeatId, tensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("plan-beat-mismatch"));
        if (!string.Equals(plan.SourceTensorHashBlake2b, tensor.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("plan-tensor-hash-mismatch"));
        if (!string.Equals(meiEnv.BeatId, tensor.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("env-beat-mismatch"));
        if (!string.Equals(meiEnv.SourceTensorHashBlake2b, tensor.TensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("env-tensor-hash-mismatch"));
        if (string.IsNullOrEmpty(motifHash))
            throw new InvalidOperationException(Reason("motif-hash-empty"));
        if (motifHash.Length != 64 || !IsHex(motifHash))
            throw new InvalidOperationException(Reason("motif-hash-not-64hex"));

        var storyTag = request.StoryCategory.ToString();
        var nativityTag = request.NativityLane.ToString();

        var baseReceipt = EspBgmSigner.Assemble(tensor, storyTag, nativityTag);

        // (env, motif)-keyed perturbation: 4 ESP axes, delta in [-0.10, +0.10].
        var bass = Clamp(baseReceipt.AmbientBass + CoupledDelta(meiEnv.EnvironmentHashBlake2b, motifHash, 0));
        var reverb = Clamp(baseReceipt.ReverbDepth + CoupledDelta(meiEnv.EnvironmentHashBlake2b, motifHash, 1));
        var instability = Clamp(baseReceipt.HarmonicInstability + CoupledDelta(meiEnv.EnvironmentHashBlake2b, motifHash, 2));
        var silence = Clamp(baseReceipt.SilenceDistribution + CoupledDelta(meiEnv.EnvironmentHashBlake2b, motifHash, 3));

        return baseReceipt with
        {
            AmbientBass = bass,
            ReverbDepth = reverb,
            HarmonicInstability = instability,
            SilenceDistribution = silence,
        };
    }

    private const double DeltaMagnitude = 0.10;

    private static double CoupledDelta(string envHash, string motifHash, int axisIndex)
    {
        var seed = $"{Ns}|{envHash}|{motifHash}|{axisIndex}";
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
