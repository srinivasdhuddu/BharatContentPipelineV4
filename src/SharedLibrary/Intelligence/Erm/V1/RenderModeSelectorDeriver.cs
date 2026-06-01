// Bharat Cinema OS - Epic G5a. ERM render-mode-selector deriver.
// Pure-static. Wraps existing ErmRenderSigner.Assemble math into
// a cross-bound entry point: validates request + tensor + plan
// signatures + plan<->tensor coherence + 64-hex worldMemoryHash,
// then applies a deterministic (planHash, worldMemoryHash)-keyed
// perturbation to every renderer-bias axis so renderer responds
// to plan AND world memory. Story / nativity tags flow from the
// signed request. Retires substitution debt D5 (ERM single-mode).
// Reason-trace cinema.erm.render. Charter rule 12 honoured.

using System;
using System.Text;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Erm.V1;

public static class RenderModeSelectorDeriver
{
    public const string Ns = "cinema.erm.render";

    /// <summary>
    /// Derive an unsigned <see cref="ErmRenderReceipt"/> from a
    /// signed (request, tensor, plan) tuple plus a 64-hex
    /// worldMemoryHash. Story / nativity axis tags flow from the
    /// signed request. Caller signs via
    /// <see cref="ErmRenderSigner.Sign"/>.
    /// </summary>
    public static ErmRenderReceipt Derive(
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

        var baseReceipt = ErmRenderSigner.Assemble(tensor, storyTag, nativityTag);

        var diffusion = Clamp(baseReceipt.LightingDiffusion + CoupledDelta(plan.PlanHashBlake2b, worldMemoryHash, 0));
        var shadow = Clamp(baseReceipt.ShadowStability + CoupledDelta(plan.PlanHashBlake2b, worldMemoryHash, 1));
        var color = Clamp(baseReceipt.ColorBreathing + CoupledDelta(plan.PlanHashBlake2b, worldMemoryHash, 2));
        var depth = Clamp(baseReceipt.DepthFalloff + CoupledDelta(plan.PlanHashBlake2b, worldMemoryHash, 3));

        return baseReceipt with
        {
            LightingDiffusion = diffusion,
            ShadowStability = shadow,
            ColorBreathing = color,
            DepthFalloff = depth,
        };
    }

    private const double DeltaMagnitude = 0.10;

    private static double CoupledDelta(string planHash, string worldHash, int axisIndex)
    {
        var seed = $"{Ns}|{planHash}|{worldHash}|{axisIndex}";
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
