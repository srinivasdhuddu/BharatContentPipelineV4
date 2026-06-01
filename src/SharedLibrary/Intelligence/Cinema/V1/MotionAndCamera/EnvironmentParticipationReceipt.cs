// Bharat Cinema OS - Phase C. Environment participation receipt.
// MEI basic per roadmap DoD: each env axis is driven by exactly
// two ENS emotional axes. Reason-trace cinema.env.participation.

namespace SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;

public sealed record EnvironmentParticipationReceipt(
    string Schema,
    string JobId,
    string ShotId,
    double WindBias,
    double FogBias,
    double LightBias,
    string SourceTensorHashBlake2b,
    string SourcePlanHashBlake2b,
    string SourceRequestHashBlake2b,
    string EnvHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.env.participation.v1";
}
