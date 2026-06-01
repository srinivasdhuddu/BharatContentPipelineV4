// Bharat Cinema OS - Epic L5.
// Signed audit verdict that a PleGrammarPacket matches the locked
// N1 Telugu canonical values. Schema cinema.ple.grammar.n1.audit.v1.

namespace SharedLibrary.Intelligence.Ple.V1;

public sealed record PleN1TeluguGrammarAuditReceipt(
    string Schema,
    string NativityAxisTag,
    bool Pass,
    string FailedAxis,
    string Reason,
    double ExpectedGestureRhythm,
    double ExpectedEyeContactNorm,
    double ExpectedSilenceBehaviour,
    double ExpectedDevotionalIntensity,
    double ExpectedCinematicTiming,
    double ObservedGestureRhythm,
    double ObservedEyeContactNorm,
    double ObservedSilenceBehaviour,
    double ObservedDevotionalIntensity,
    double ObservedCinematicTiming,
    string SourcePacketHashBlake2b,
    string AuditHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ple.grammar.n1.audit.v1";

    public const string AxisNone = "none";
    public const string AxisNativityTag = "nativity-axis-tag";
    public const string AxisGestureRhythm = "gesture-rhythm";
    public const string AxisEyeContactNorm = "eye-contact-norm";
    public const string AxisSilenceBehaviour = "silence-behaviour";
    public const string AxisDevotionalIntensity = "devotional-intensity";
    public const string AxisCinematicTiming = "cinematic-timing";
    public const string AxisSignature = "signature";
}
