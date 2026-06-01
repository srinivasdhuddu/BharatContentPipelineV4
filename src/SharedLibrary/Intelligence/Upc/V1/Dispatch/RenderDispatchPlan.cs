// Bharat Cinema OS · Phase A sub-step A.1 · RenderDispatchPlan IR.
//
// The deterministic projection a signed UpcPerformancePlanReceipt
// becomes BEFORE any render leg (A1..A5) receives input. Closes
// AIM Law 4: "PerformancePlan IR is the only render contract."
//
// Schema tag: cinema.upc.dispatch.v1
//
// Every field is a Blake2b-256 hex hash of the canonical input that
// the corresponding render leg consumes:
//   - FramesInputHashBlake2b      → BlenderRunner            (A1)
//   - MotionInputHashBlake2b      → ActionScriptEmitter      (A2)
//   - SpeechInputHashBlake2b      → PiperRunner              (A3)
//   - MuxInputHashBlake2b         → FfmpegMuxer              (A4)
//   - AssetsManifestHashBlake2b   → SeedAssetLibrary loader  (A5)
//
// The plan hash that produced this dispatch is echoed in
// SourcePlanHashBlake2b — a render receipt downstream MUST quote
// this exact value so the chain is auditable end-to-end.

namespace SharedLibrary.Intelligence.Upc.V1.Dispatch;

public sealed record RenderDispatchPlan(
    string Schema,
    string SourcePlanHashBlake2b,
    string StoryNodeId,
    string NativityLane,
    string EmbodimentId,
    string BeatId,
    string FramesInputHashBlake2b,
    string MotionInputHashBlake2b,
    string SpeechInputHashBlake2b,
    string MuxInputHashBlake2b,
    string AssetsManifestHashBlake2b,
    string DispatchHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.upc.dispatch.v1";
}
