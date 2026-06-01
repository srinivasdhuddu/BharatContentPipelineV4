// Bharat Cinema OS · E35 — Cinematic Muscle System (CMS).
// Deterministic emotional biomechanics curves derived from ENS tensor.
// Five axes: shoulder weight, breathing depth, eye fixation, gesture
// hesitation, balance instability. No clip libraries.

namespace SharedLibrary.Intelligence.Cms.V1;

/// <summary>
/// Signed rig-curve receipt: per-axis biomechanical scalars derived
/// from an ENS emotional tensor for one beat.
/// </summary>
public sealed record CmsRigCurveReceipt(
    string Schema,
    string BeatId,
    string EmbodimentId,
    double ShoulderWeight,
    double BreathingDepth,
    double EyeFixation,
    double GestureHesitation,
    double BalanceInstability,
    string SourceTensorHashBlake2b,
    string CurveHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cms.rigcurve.v1";
}
