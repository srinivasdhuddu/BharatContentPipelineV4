// Bharat Cinema OS · E42 — Symbolic Motion Language (SML).

namespace SharedLibrary.Intelligence.Sml.V1;

public enum ArchetypeKind
{
    Neutral = 0,
    Hero = 1,
    Villain = 2,
}

public sealed record SmlMotionReceipt(
    string Schema,
    string ShotId,
    string EmbodimentId,
    ArchetypeKind Archetype,
    double AngularPathBias,
    double CircularPathBias,
    double RhythmContinuity,
    double InterruptionFrequency,
    string MotionHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.sml.motion.v1";
}
