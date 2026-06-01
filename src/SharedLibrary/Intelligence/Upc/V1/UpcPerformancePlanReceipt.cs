// Bharat Cinema OS · E47 — Unified Performance Compiler (UPC).
// (StoryNode, NativityLane, Embodiment, ENS) → one signed
// orchestrated PerformancePlan bundling rig curves, camera path,
// environment ticks, BGM stems, VFX cues, lipsync curves.
// UPC is the heart of the post-amendment architecture.

namespace SharedLibrary.Intelligence.Upc.V1;

public sealed record UpcPerformancePlanReceipt(
    string Schema,
    string StoryNodeId,
    string NativityLane,
    string EmbodimentId,
    string BeatId,
    string SourceTensorHashBlake2b,
    string RigCurvesHashBlake2b,
    string CameraPathHashBlake2b,
    string EnvironmentHashBlake2b,
    string BgmStemsHashBlake2b,
    string VfxCuesHashBlake2b,
    string LipsyncCurvesHashBlake2b,
    string PlanHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.upc.plan.v1";
}
