// Bharat Cinema OS · E44 — Real Performance Runtime + Lipsync (RPR).
// Fixture-first primitive: deterministic per-frame rig + lipsync digest.
// Live Blender backend operator-boundary behind RUN_RPR_LIVE=1.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Rpr.V1;

/// <summary>
/// One frame of rigged-character performance + audio-driven lipsync.
/// </summary>
public sealed record RprFrame(
    int FrameIndex,
    string RigStateHashBlake2b,
    string LipsyncVisemeCurveHashBlake2b);

/// <summary>
/// Signed performance receipt for one shot of real cinematic performance.
/// Frame-merkle = Blake2b over pipe-joined RigState|Lipsync per frame.
/// </summary>
public sealed record RprPerformanceReceipt(
    string Schema,
    string ShotId,
    string EmbodimentId,
    int FrameCount,
    int FramesPerSecond,
    string BackendKind,
    string FrameMerkleHashBlake2b,
    string LipsyncCurveAggregateHashBlake2b,
    string ReceiptHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rpr.performance.v1";
    public const string BackendFixture = "fixture";
    public const string BackendBlender = "blender";
}
