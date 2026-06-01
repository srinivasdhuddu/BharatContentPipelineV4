// Bharat Cinema OS - Epic I3. Real-frame critic + explorer wiring.
// Pure-static. Binds ReflectiveCritic (Phase E) and
// PossibilityExplorer (Phase F) to a signed FrameBundleReceipt
// (Epic I2) instead of arbitrary caller-supplied placeholder
// bytes. The merkle hash of the bundle is the frame digest that
// flows into the critic / explorer. This is what finally retires
// substitution debt D9 (no-real-frame-surface).
//
// Vow 8: when RUN_REAL_RENDER=1, the bundle's merkle came from a
// real Blender 5.1 EEVEE-Next render. Under the charter suite the
// bundle is produced by the deterministic-stub backend, but the
// wiring is bit-identical. No silent substitution.

using System;
using System.Numerics;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;
using SharedLibrary.Intelligence.Cinema.V1.Reflection;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Upc.V1;

namespace SharedLibrary.Intelligence.Rpr.V1;

public static class RealFrameCritic
{
    public const string Ns = "cinema.rpr.critic";

    public static CritiqueReport AnalyseFromBundle(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        MotionGrammarReceipt motion,
        CinematicAttentionReceipt attention,
        MotifEngineReceipt motif,
        FrameBundleReceipt bundle,
        double passThreshold = ReflectiveCritic.DefaultPassThreshold)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        ValidateBundle(bundle, tensor.BeatId);
        var frameBytes = Convert.FromHexString(bundle.FrameBytesMerkleHashBlake2b);
        return ReflectiveCritic.Analyse(
            request, tensor, motion, attention, motif, frameBytes, passThreshold);
    }

    public static PossibilityBundle ExploreFromBundle(
        CinemaOsRequest request,
        EnsEmotionalTensor baseTensor,
        UpcPerformancePlanReceipt plan,
        FrameBundleReceipt bundle,
        string shotId,
        string embodimentId,
        ArchetypeKind archetype,
        int motifSeed,
        int variantCount,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(baseTensor);
        ValidateBundle(bundle, baseTensor.BeatId);
        var frameBytes = Convert.FromHexString(bundle.FrameBytesMerkleHashBlake2b);
        return PossibilityExplorer.Explore(
            request, baseTensor, plan, frameBytes,
            shotId, embodimentId, archetype, motifSeed, variantCount,
            d, eExp, n);
    }

    private static void ValidateBundle(FrameBundleReceipt bundle, string expectedBeatId)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (string.IsNullOrEmpty(bundle.BundleHashBlake2b))
            throw new InvalidOperationException(Reason("bundle-unsigned"));
        if (string.IsNullOrEmpty(bundle.SignatureHex))
            throw new InvalidOperationException(Reason("bundle-unsigned"));
        if (string.IsNullOrEmpty(bundle.FrameBytesMerkleHashBlake2b))
            throw new InvalidOperationException(Reason("bundle-merkle-empty"));
        if (!string.Equals(bundle.BeatId, expectedBeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(
                Reason($"beat-mismatch|tensor={expectedBeatId}|bundle={bundle.BeatId}"));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
