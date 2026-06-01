// Bharat Cinema OS - Phase D7 - Procedural shader VFX patch
// signed receipt.
//
// Sealed record carrying the locked shader-VFX-patch specification
// produced by ShaderVfxPatchSpecAssembler. The receipt cryptographically
// pins:
//
//   - Kind             (Aura | Caustics | Glow | Smoke)
//   - IntensityScalar  (emission strength multiplier, > 0)
//   - HueDegrees       ([0, 360))
//   - Seed
//   - SpecHashBlake2b  (over canonical receipt minus hash+sig)
//   - SignatureHex     (RSA over the SpecHashBlake2b mod n)
//
// The receipt is the upstream input to ShaderVfxNodegroupEmitter
// (the bpy script writer). The signature verifies under the charter
// triple (D=2753, E=17, N=3233) for fixtures.
//
// Schema tag = "rcos.pae.shader.vfx.v1".
// Reason-trace Ns = "rcos.pae.shader.vfx".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record ShaderVfxPatchSpec(
    string Schema,
    string Kind,
    double IntensityScalar,
    double HueDegrees,
    long   Seed,
    string SpecHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.pae.shader.vfx.v1";
}
