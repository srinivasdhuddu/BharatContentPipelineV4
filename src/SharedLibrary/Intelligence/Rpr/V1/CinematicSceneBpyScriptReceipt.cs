// Bharat Cinema OS - Phase M3 - CinematicSceneBpyScriptReceipt.
//
// Signed Blender Python source that, when run under
// `RUN_REAL_RENDER=1`, imports the M2 T7 asset bundle
// (lead character + companion character + open-battlefield
// environment), builds 3-point cinematic lighting, places a
// cinematic camera, and renders at 1920x1080 - the visual
// upgrade of Epic I1 demanded by the
// `src/MyBrotherMemory/14_RCO_REAL_OUTPUT.md` plan.
//
// Determinism contract (same axis as RiggedArmatureBpyScript):
//   * Script source is a pure function of (cms axes, erm axes,
//     T7 bundle entries, FramesPerBeat). No clocks, no GUIDs.
//   * Numeric formatting uses InvariantCulture "F6".
//
// Cross-binding contract:
//   * cms.BeatId == erm.BeatId
//   * cms.SourceTensorHashBlake2b == erm.SourceTensorHashBlake2b
//   * erm.StoryAxisTag == bundle.StoryAxisTag
//   * erm.NativityAxisTag == bundle.NativityAxisTag
//   * cms, erm, bundle all already signed (non-empty
//     hash + signature).
//
// Schema tag: cinema.rpr.cinematic-scene.v1.

namespace SharedLibrary.Intelligence.Rpr.V1;

public sealed record CinematicSceneBpyScriptReceipt(
    string Schema,
    string BeatId,
    string EmbodimentId,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    int FramesPerBeat,
    int ResolutionX,
    int ResolutionY,
    string ScriptSource,
    string SourceCurveHashBlake2b,
    string SourceRenderHashBlake2b,
    string SourceAssetBundleHashBlake2b,
    string ScriptHashBlake2b,
    string Reason,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rpr.cinematic-scene.v1";

    // Locked cinematic resolution for the T7/N1/F1 cell. M4
    // EeveeNextRunner inherits these via the script body.
    public const int CinemaResolutionX = 1920;
    public const int CinemaResolutionY = 1080;
}
