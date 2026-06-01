// Bharat Cinema OS - Epic I1 - signed Blender Python rig script.
// Deterministic bpy source generated from G1 CmsRigCurveReceipt
// (biomechanics axes) + G5a ErmRenderReceipt (renderer biases).

namespace SharedLibrary.Intelligence.Rpr.V1;

public sealed record RiggedArmatureBpyScriptReceipt(
    string Schema,
    string BeatId,
    string EmbodimentId,
    string StoryAxisTag,
    string NativityAxisTag,
    int FramesPerBeat,
    string ScriptSource,
    string SourceCurveHashBlake2b,
    string SourceRenderHashBlake2b,
    string ScriptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rpr.bpy.v1";
}
