// Bharat Cinema OS · Tier 2.8 · TruthLadderInput.
//
// Input to the TruthLadderResolver. Carries the 8-attestation pass
// count + visual-gate + reflective-critique flags + optional operator
// downgrade flag. The resolver maps this to exactly one of the three
// TruthVerdict outcomes. Sealed primary-ctor only.

namespace SharedLibrary.Intelligence.TruthLadder.V1;

public sealed record TruthLadderInput(
    string SourceRequestHashBlake2b,
    string PerformancePlanHashBlake2b,
    int    AttestationPassCount,
    bool   VisualGatePass,
    bool   ReflectiveCritiquePass,
    bool?  OperatorDeclaredSlideshow)
{
    public const string SchemaTag = "cinema.truthladder.input.v1";

    public const int RequiredAttestationCount = 8;
}
