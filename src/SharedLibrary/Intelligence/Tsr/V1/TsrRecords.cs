// Bharat Cinema OS · Tier 3.6 · TSR (Temporal Subjectivity Runtime).
//
// Per-character subjective-time curve τ(t_obj) compiled as a strictly
// non-decreasing piecewise-linear function defined by knots
// (t_obj_k, t_subj_k). Curve manifest is signed by brother-canon RSA.
//
// At a query time t_obj inside [first.knot.t_obj, last.knot.t_obj]:
//   t_subj = linear-interp(t_obj on knots)
//   slope  = (t_subj[k+1] - t_subj[k]) / (t_obj[k+1] - t_obj[k])
//
// Subjective slope is composed with the observer's LivedState.
// ExistentialTension channel (substrate v1 picks a single channel) to
// emit deterministic render hints:
//   modulatedSlope = slope * (1 + TensionGainCoefficient * tension)
//   motionBlurFactor    = clamp(modulatedSlope,            FactorMin, FactorMax)
//   soundStretchFactor  = clamp(modulatedSlope,            FactorMin, FactorMax)
//   cutTempoMultiplier  = clamp(1 / modulatedSlope,        FactorMin, FactorMax)
//
// Pure-static. NO LLM. NO randomness. Deterministic & byte-identical.
//
// Charter Ns:
//   cinema.metaphysics.tsr.compiler / .curve / .hints

namespace SharedLibrary.Intelligence.Tsr.V1;

public sealed record SubjectiveTimeKnot(
    double ObjectiveTime,
    double SubjectiveTime)
{
    public const string SchemaTag = "cinema.metaphysics.tsr.knot.v1";
}

public sealed record SubjectiveTimeCurve(
    string Schema,
    string CharacterId,
    System.Collections.Generic.IReadOnlyList<SubjectiveTimeKnot> Knots,
    string ContentIdBlake2b,
    string CurveHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.metaphysics.tsr.curve.v1";
    public const int    MinKnots  = 2;
}

public sealed record TsrRenderHints(
    string Schema,
    string CharacterId,
    double ObjectiveTime,
    double SubjectiveTime,
    double RawSlope,
    double ModulatedSlope,
    double MotionBlurFactor,
    double SoundStretchFactor,
    double CutTempoMultiplier,
    string CurveContentId,
    string ContentIdBlake2b,
    string HintsHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag                  = "cinema.metaphysics.tsr.hints.v1";
    public const double FactorMin                  = 0.25;
    public const double FactorMax                  = 4.0;
    public const double TensionGainCoefficient     = 1.0;  // tension ∈ [0,1] doubles slope at max
}
