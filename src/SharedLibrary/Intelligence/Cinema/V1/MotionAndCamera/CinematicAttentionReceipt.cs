// Bharat Cinema OS - Phase C. Cinematic attention (camera intent)
// receipt. Camera framing / lens / pacing emerge from the ENS
// tensor and feed into A1's Blender script. Reason-trace
// cinema.camera.intent.

namespace SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;

public sealed record CinematicAttentionReceipt(
    string Schema,
    string JobId,
    string ShotId,
    double FramingTightness,
    double LensFocalNorm,
    double PacingTempo,
    double DwellRatio,
    double VerticalIntent,
    string SourceTensorHashBlake2b,
    string SourcePlanHashBlake2b,
    string SourceRequestHashBlake2b,
    string AttentionHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.camera.intent.v1";
}
