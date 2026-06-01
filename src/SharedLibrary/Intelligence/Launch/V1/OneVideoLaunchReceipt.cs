// Bharat Cinema OS - Epic L6.
// Signed end-of-chain receipt declaring ONE (T7,N1,F1) video
// authorised for launch. Cross-binds the 6 upstream signed
// receipts that together form the launch contract.
// SchemaTag cinema.launch.onevideo.v1.

namespace SharedLibrary.Intelligence.Launch.V1;

public sealed record OneVideoLaunchReceipt(
    string Schema,
    string StoryAxisTag,
    string NativityAxisTag,
    string FormatAxisTag,
    string LeadBeatId,
    int BeatCount,
    double DurationSeconds,
    double RequiredSeconds,
    bool Pass,
    string FailedStage,
    string Reason,
    string CtveAuthorisationHashBlake2b,
    string DemoHashBlake2b,
    string PerformanceContractHashBlake2b,
    string WavBundleHashBlake2b,
    string IdentityContinuityWitnessHashBlake2b,
    string PleN1GrammarAuditHashBlake2b,
    string ChainMerkleHashBlake2b,
    string LaunchHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.launch.onevideo.v1";

    // N18 Phase U Wave U.2 (2026-05-30): the LaunchStoryAxisTag const
    // was drained. The launch story tag is now operator-supplied at
    // L6 Authorise via the AxisCell parameter (resolved through
    // IStoryRegistry). The receipt's StoryAxisTag INSTANCE field
    // continues to carry the chosen value through the signing chain.
    // NativityAxisTag + FormatAxisTag consts remain until Wave U.4
    // (NicheRegistry) / U.5 (StyleRegistry / FormatRegistry).

    /// <summary>Locked launch nativity lane (Telugu).</summary>
    public const string LaunchNativityAxisTag = "N1-telugu";

    /// <summary>Locked launch format (F1 Full 3D Runtime Cinema).</summary>
    public const string LaunchFormatAxisTag = "F1-full-3d-runtime-cinema";

    public const string StageNone = "none";
    public const string StageInput = "input";
    public const string StageStoryAxis = "story-axis-tag";
    public const string StageNativityAxis = "nativity-axis-tag";
    public const string StageFormatAxis = "format-axis-tag";
    public const string StageCtveAuthorisation = "ctve-authorisation";
    public const string StageDemo = "i4-demo";
    public const string StagePerformanceContract = "l1-performance-contract";
    public const string StageWavBundle = "l2-wav-bundle";
    public const string StageIdentityContinuity = "l4-identity-continuity";
    public const string StagePleN1Grammar = "l5-ple-n1-grammar";
    public const string StageDuration = "duration";
}
