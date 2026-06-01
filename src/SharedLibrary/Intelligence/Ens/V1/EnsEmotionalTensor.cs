// Bharat Cinema OS · E34 — Emotional Nervous System tensor primitive.
// Per Jira KAN-328: signed EmotionalTensor per beat. Downstream
// subsystems read ENS instead of carrying scalar moods.

namespace SharedLibrary.Intelligence.Ens.V1;

/// <summary>
/// Per-beat emotional tensor. All axes are clamped [0,1]. Deterministic.
/// </summary>
public sealed record EnsEmotionalTensor(
    string BeatId,
    double Tension,
    double Divinity,
    double Grief,
    double Intimacy,
    double Awe,
    double Fear,
    double Hope,
    double WarPressure,
    string TensorHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ens.tensor.v1";
}
