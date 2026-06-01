// Bharat Cinema OS · Tier 6.4 · Stream12 Cpbr + Erse records.
//
// Cpbr = Cross-Pillar Boundary Receipt: a signed claim that crossing
// from one signed pillar artifact to another preserved a named set
// of invariants. Erse = Episodic Receipt Synchronization: chains an
// ordered list of Cpbrs into one episodic root (prev-hash chain).

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.PillarBoundary.V1;

public enum PillarId
{
    Brf            = 1,
    Performance    = 2,
    Environment    = 3,
    SymbolicVfx    = 4,
    EmergentScore  = 5,
    Lipsync        = 6,
}

public sealed record BoundaryInvariantCheck(
    string InvariantName,
    bool   Held)
{
    public const int InvariantNameMinLen = 3;
    public const int InvariantNameMaxLen = 96;
}

public sealed record CrossPillarBoundaryReceipt(
    string                                  Schema,
    long                                    SequenceIndex,
    string                                  BeatId,
    PillarId                                SourcePillar,
    int                                     SourcePillarOrdinal,
    PillarId                                TargetPillar,
    int                                     TargetPillarOrdinal,
    string                                  SourceArtifactHashHex,
    string                                  TargetArtifactHashHex,
    IReadOnlyList<BoundaryInvariantCheck>   Invariants,
    IReadOnlyList<string>                   ReasonTrace,
    string                                  ReceiptHashBlake2bHex,
    string                                  SignatureHex)
{
    public const string SchemaTag           = "cinema.pillar.boundary.receipt.v1";
    public const int    MinInvariantCount   = 1;
    public const int    MaxInvariantCount   = 32;
    public const int    MinReasonTraceCount = 3;
    public const int    HashHexBytes        = 64;
    public const int    PillarCount         = 6;
}

public sealed record EpisodicReceiptSync(
    string                                          Schema,
    string                                          EpisodeId,
    IReadOnlyList<CrossPillarBoundaryReceipt>       Receipts,
    IReadOnlyList<string>                           PrevHashChain,
    string                                          EpisodicRootHashBlake2bHex,
    IReadOnlyList<string>                           ReasonTrace,
    string                                          SyncHashBlake2bHex,
    string                                          SignatureHex)
{
    public const string SchemaTag           = "cinema.pillar.boundary.episodic.sync.v1";
    public const int    MinReceiptCount     = 1;
    public const int    MaxReceiptCount     = 256;
    public const int    MinReasonTraceCount = 3;
    public const int    HashHexBytes        = 64;
}
