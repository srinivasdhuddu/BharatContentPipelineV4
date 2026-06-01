// Bharat Cinema OS - MaterialLibrary §3.2.
//
// Code-defined node-group recipe for one EEVEE-Next stylized packet.
// All parameters are integers (no floats) so canonical JSON is
// byte-identical across platforms and Blake2b hashing is exact.
// Color channels are 0..255 sRGB; intensities/strength are 0..100;
// outline thickness is 0..10 px. The recipe is the deterministic
// input from which the bpy node-group is constructed at runtime.
//
// Reason-trace Ns = "rcos.mat".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record MaterialRecipe(
    MaterialPacketId Id,
    string Name,
    int HighlightR,
    int HighlightG,
    int HighlightB,
    int MidR,
    int MidG,
    int MidB,
    int ShadowR,
    int ShadowG,
    int ShadowB,
    int RimIntensity,
    int SssApproxStrength,
    int OutlineThicknessPx,
    int PaperGrainSeed,
    string Schema)
{
    public const string SchemaTag = "rcos.mat.recipe.v1";
}
