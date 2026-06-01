// Bharat Cinema OS · Tier 4.4 · SIL — Scene Invention Layer (substrate v1).
//
// Charter (AIM ch.12): SIL proposes; PolicyKernel disposes. Six engines
// emit signed proposals carrying score + counterfactual + reason-trace
// (Ns-tagged, ≥3 entries). v1 substrate ships the proposal/bundle
// contract + the FIRST engine (EmotionalTopology). Engines 2..6 are
// declared in the SilEngineId enum and reserved for additive
// extension (Law 15 no-delete: bundle accepts variable engine counts).
//
// Brutal-honesty gap: 5 of 6 engines (AttentionPhysics, SymbolicVfx,
// SoulRhythm, DirectorialIntelligence, CinematicDiscovery) are
// substrate-stubs (enum value declared, no engine class yet). The
// SilBundle structurally accommodates any engine count ≥1 so future
// engines extend without breaking signatures of existing bundles.
//
// Charter Ns:
//   cinema.sil.shot
//   cinema.sil.engine.proposal
//   cinema.sil.engine.topology
//   cinema.sil.bundle

namespace SharedLibrary.Intelligence.Sil.V1;

public enum SilEngineId
{
    EmotionalTopology        = 1,
    AttentionPhysics         = 2,
    SymbolicVfxLanguage      = 3,
    SoulRhythm               = 4,
    DirectorialIntelligence  = 5,
    CinematicDiscovery       = 6,
}

public sealed record ShotProposal(
    string                                          Schema,
    int                                             ShotIndex,
    string                                          LocationToken,
    int                                             TimeOfDayOrdinal,
    SharedLibrary.Intelligence.Ecpe.V1.EmotionFieldId DominantRasa,
    double                                          Score,
    System.Collections.Generic.IReadOnlyList<string> ReasonTrace)
{
    public const string SchemaTag           = "cinema.sil.shot.v1";
    public const int    MinReasonTraceCount = 3;
    public const double ScoreMin            = 0.0;
    public const double ScoreMax            = 1.0;
}

public sealed record SilEngineProposal(
    string                                          Schema,
    SilEngineId                                     Engine,
    int                                             EngineOrdinal,
    string                                          Ns,
    System.Collections.Generic.IReadOnlyList<ShotProposal> RankedProposals,
    ShotProposal?                                   Counterfactual,
    System.Collections.Generic.IReadOnlyList<string> ReasonTrace,
    string                                          ContentIdBlake2b,
    string                                          ProposalHashBlake2b,
    string                                          SignatureHex)
{
    public const string SchemaTag           = "cinema.sil.engine.proposal.v1";
    public const int    MinReasonTraceCount = 3;
    public const int    MinRankedCount      = 1;
}

public sealed record SilBundle(
    string                                            Schema,
    string                                            SceneId,
    long                                              BeatIndex,
    string                                            DirectiveContentId,
    System.Collections.Generic.IReadOnlyList<SilEngineProposal> EngineProposals,
    string                                            BundleHashBlake2b,
    string                                            SignatureHex)
{
    public const string SchemaTag       = "cinema.sil.bundle.v1";
    public const int    MinEngineCount  = 1;
    public const int    MaxEngineCount  = 6;
}
