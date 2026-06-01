// Bharat Cinema OS - Phase E. Reflective critic report receipt.
// CritiqueReport carries the four scalar scores in [0,1] plus the
// signed upstream lineage so the verdict is auditable. Reason-trace
// cinema.reflect.critic.

namespace SharedLibrary.Intelligence.Cinema.V1.Reflection;

public sealed record CritiqueReport(
    string Schema,
    string JobId,
    double EmotionalContinuity,
    double PacingFatigue,
    double SymbolicCoherence,
    double AttentionDrift,
    bool Verdict,
    string SourceTensorHashBlake2b,
    string SourceMotifHashBlake2b,
    string SourceAttentionHashBlake2b,
    string SourceMotionHashBlake2b,
    string SourceRequestHashBlake2b,
    string FrameDigestHashBlake2b,
    string CritiqueHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.critic.v1";
}
