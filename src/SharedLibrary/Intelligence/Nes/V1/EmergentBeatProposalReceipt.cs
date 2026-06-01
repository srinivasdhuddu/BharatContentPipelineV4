// Bharat Cinema OS - Epic H2 - signed emergent beat proposal.
// Output of NarrativeEnergySimulator.Propose. Carries proposed
// delta tensor, beat archetype, intensity, counterfactual reason.

namespace SharedLibrary.Intelligence.Nes.V1;

public enum EmergentBeatArchetype
{
    Confrontation = 0,
    Drift = 1,
    Stillness = 2,
    Threshold = 3,
}

public sealed record EmergentBeatProposalReceipt(
    string Schema,
    string ProposedBeatId,
    string StoryAxisTag,
    string NativityAxisTag,
    EmergentBeatArchetype Archetype,
    double DeltaTension,
    double DeltaDivinity,
    double DeltaGrief,
    double DeltaHope,
    double Pressure,
    double Intensity,
    double Confidence,
    string CounterfactualReason,
    string SourceTensorHashBlake2b,
    string SourceLedgerHashBlake2b,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.nes.beat.v1";

    /// <summary>
    /// Threshold above which an emergent beat is warranted.
    /// </summary>
    public const double EmergenceThreshold = 0.75;
}
