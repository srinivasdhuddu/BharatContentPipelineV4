// Bharat Cinema OS · E37 — Dynamic Cinematic Attention (DCA).
// Camera as emotional attention: push / pull / dwell / cut emerges
// from ENS curvature between two consecutive tensors.

namespace SharedLibrary.Intelligence.Dca.V1;

public enum CameraActionKind
{
    Dwell = 0,
    Push = 1,
    Pull = 2,
    Cut = 3,
}

/// <summary>
/// Signed camera-attention decision for a beat transition.
/// </summary>
public sealed record DcaAttentionReceipt(
    string Schema,
    string FromBeatId,
    string ToBeatId,
    CameraActionKind ActionKind,
    double CurvatureMagnitude,
    double IntensityDelta,
    string SourceTensorFromHashBlake2b,
    string SourceTensorToHashBlake2b,
    string AttentionHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.dca.attention.v1";

    public const double DwellMagnitudeBelow = 0.10;
    public const double CutMagnitudeAtOrAbove = 0.60;
    public const double PushPullIntensityThreshold = 0.05;
}
