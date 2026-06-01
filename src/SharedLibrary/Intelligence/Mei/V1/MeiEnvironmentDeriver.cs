// Bharat Cinema OS - Epic G2. MEI environment deriver.
// Pure-static. Wraps the existing MeiEnvironmentSigner.Assemble
// math into a cross-bound entry point: validates request + tensor
// + plan signatures + plan<->tensor coherence + worldMemoryHash
// well-formedness, then applies a deterministic worldMemoryHash-
// keyed perturbation to each environment axis so worlds genuinely
// react to narrative state (the substitution-debt D2 root cause:
// MEI receipts existed but nothing made env respond to story
// memory). Story / nativity axis tags are taken from the signed
// request, removing the "free string" hole. Reason-trace
// cinema.mei.env. Retires substitution debt D2 (MEI unread).
// Charter rule 12: no silent fallback - every binding failure
// throws with the namespace echoed in the reason.
//
// Worldmemory coupling: per-axis delta in [-0.10, +0.10] derived
// from Blake2b-256("cinema.mei.env|" + worldMemoryHash +
// "|" + axisIndex)[0..7] reinterpreted as unsigned-be int64 and
// mapped to the closed interval, then added to the base scalar
// before re-clamping. Determinism: same (tensor, worldMemoryHash)
// always yields the same env receipt. Reactivity: a different
// worldMemoryHash always yields a different EnvironmentHashBlake2b
// (proven by test).

using System;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Mei.V1;

public static class MeiEnvironmentDeriver
{
    public const string Ns = "cinema.mei.env";

    /// <summary>
    /// Derive an unsigned <see cref="MeiEnvironmentReceipt"/> from a
    /// signed (request, tensor, plan) tuple plus a worldMemoryHash.
    /// All three receipts must be signed and mutually consistent
    /// (plan.BeatId == tensor.BeatId, plan.SourceTensorHashBlake2b ==
    /// tensor.TensorHashBlake2b). The worldMemoryHash MUST be a
    /// 64-char hex string (Blake2b-256). Story / nativity axis tags
    /// flow from the signed request so they cannot be free-typed.
    /// The receipt returned is unsigned; the caller signs via
    /// <see cref="MeiEnvironmentSigner.Sign"/>.
    /// </summary>
    public static MeiEnvironmentReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        string worldMemoryHash)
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
        if (string.IsNullOrEmpty(worldMemoryHash))
            throw new InvalidOperationException(Reason("world-memory-hash-empty"));
        if (worldMemoryHash.Length != 64 || !IsHex(worldMemoryHash))
            throw new InvalidOperationException(Reason("world-memory-hash-not-64hex"));

        var storyTag = request.StoryCategory.ToString();
        var nativityTag = request.NativityLane.ToString();

        var baseReceipt = MeiEnvironmentSigner.Assemble(tensor, storyTag, nativityTag);

        // World-memory-keyed perturbation: 5 axes, delta in [-0.10, +0.10].
        var wind = Clamp(baseReceipt.WindIntensity + WorldDelta(worldMemoryHash, 0));
        var particles = Clamp(baseReceipt.ParticleDensity + WorldDelta(worldMemoryHash, 1));
        var fog = Clamp(baseReceipt.VolumetricFogDensity + WorldDelta(worldMemoryHash, 2));
        var water = Clamp(baseReceipt.WaterTurbulence + WorldDelta(worldMemoryHash, 3));
        var light = Clamp(baseReceipt.LightDensity + WorldDelta(worldMemoryHash, 4));

        return baseReceipt with
        {
            WindIntensity = wind,
            ParticleDensity = particles,
            VolumetricFogDensity = fog,
            WaterTurbulence = water,
            LightDensity = light,
        };
    }

    private const double DeltaMagnitude = 0.10;

    private static double WorldDelta(string worldMemoryHash, int axisIndex)
    {
        var seed = $"{Ns}|{worldMemoryHash}|{axisIndex}";
        var bytes = Encoding.UTF8.GetBytes(seed);
        var hash = Blake2bHash.Hash(bytes, 32);
        // Take first 8 bytes as unsigned big-endian, map to [-1, +1], scale by magnitude.
        ulong u = 0;
        for (int i = 0; i < 8; i++) u = (u << 8) | hash.Digest[i];
        // unit01 in [0, 1)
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
