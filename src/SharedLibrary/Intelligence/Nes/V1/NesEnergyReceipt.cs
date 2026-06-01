// Bharat Cinema OS · E43 — Narrative Energy Simulation (NES).
// Continuous tension / mythology / symbolic-gravity accumulators;
// new scenes emerge when thresholds cross (sequel of E13).

namespace SharedLibrary.Intelligence.Nes.V1;

public sealed record NesEnergyReceipt(
    string Schema,
    string BeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    double TensionPrior,
    double MythologyPrior,
    double SymbolicGravityPrior,
    double TensionIncrement,
    double MythologyIncrement,
    double SymbolicGravityIncrement,
    double TensionPosterior,
    double MythologyPosterior,
    double SymbolicGravityPosterior,
    bool TensionThresholdCrossed,
    bool MythologyThresholdCrossed,
    bool SymbolicGravityThresholdCrossed,
    bool EmergentSceneTriggered,
    string SourceTensorHashBlake2b,
    string EnergyHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.nes.energy.v1";
    public const double EmergenceThreshold = 0.75;
    public const double IncrementScale = 0.10;
}
