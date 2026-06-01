// Bharat Cinema OS · E46 — Emotional Time System (ETS).
// Psychological time dilation: pacing stretches / compresses from ENS.

namespace SharedLibrary.Intelligence.Ets.V1;

public sealed record EtsTimeReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    double BaseDurationSeconds,
    double StretchScore,
    double DilationMultiplier,
    double DilatedDurationSeconds,
    string SourceTensorHashBlake2b,
    string TimeHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ets.time.v1";
    public const double StretchScoreMin = -1.0;
    public const double StretchScoreMax = 1.0;
    public const double MultiplierAtStretchMinus1 = 0.5;
    public const double MultiplierAtStretchPlus1 = 2.0;
}
