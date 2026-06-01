// Bharat Cinema OS - Phase C. Motion grammar derivation receipt.
// Composes E42 SML archetype motion + tensor-driven micro-deltas
// (hesitation / micro-tremor / breath rhythm) into a single signed
// motion contract. Cross-binds the source ENS tensor hash, the UPC
// plan hash, and the operator request hash.

namespace SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;

/// <summary>
/// Signed motion-grammar receipt for one shot under one tensor.
/// All bias values are in [0, 1]. Reason-trace: cinema.motion.grammar.
/// </summary>
public sealed record MotionGrammarReceipt(
    string Schema,
    string JobId,
    string ShotId,
    string EmbodimentId,
    SharedLibrary.Intelligence.Sml.V1.ArchetypeKind Archetype,
    double AngularPathBias,
    double CircularPathBias,
    double RhythmContinuity,
    double InterruptionFrequency,
    double Hesitation,
    double MicroTremor,
    double BreathRhythm,
    string SourceTensorHashBlake2b,
    string SourcePlanHashBlake2b,
    string SourceRequestHashBlake2b,
    string MotionHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.motion.grammar.v1";
}
