// Bharat Cinema OS · N2 sub-step N2.3 · RarGraphCompiler.
//
// Pure-static. Ns "VL.render.rarg" (per TASK_RESOLUTION_ADAPTIVE_RENDER_GRAPH.md).
// Compiles a scene bundle into the tier-AGNOSTIC BpfIntermediate.
// Deterministic: same (scene-bundle-hash, seed) → byte-identical BPF.
// Tier never enters Compile — that is the whole point of RARG.

using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.Render.V1.Rarg;

public static class RarGraphCompiler
{
    public const string Ns = "VL.render.rarg";

    public static BpfIntermediate Compile(
        RarSceneBundle sceneBundle,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(sceneBundle);
        if (string.IsNullOrWhiteSpace(sceneBundle.SceneBundleHashBlake2b))
            throw new InvalidOperationException(Reason("scene-bundle-hash-empty"));

        var assembled = BpfIntermediateSigner.Assemble(
            sceneBundleHashBlake2b: sceneBundle.SceneBundleHashBlake2b,
            seed:                   sceneBundle.Seed);
        return BpfIntermediateSigner.Sign(assembled, d, eExp, n);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
