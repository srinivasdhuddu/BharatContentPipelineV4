// Bharat Cinema OS · Tier 3.4 (BE-16) · Memory-Sedimentation Engine.
//
// Append-only stratum ledger keyed by anchorId (a place or object id).
// Three stratum kinds (Memory, Trauma, Mythic) each with a different
// influence-evolution law over logical-time depth d (later−earlier):
//
//   Memory  : influence(d) = clamp01( deposit · exp(-decay · d) )
//   Trauma  : influence(d) = max(TraumaFloor, deposit · exp(-decay · d))  (≥ floor, never zero)
//   Mythic  : influence(d) = clamp01( deposit · (1 + amplify·log(1+occurrences)) · exp(-decay · d) )
//
// Pure-static. NO LLM. NO randomness. Deterministic & byte-identical
// across machines (Math.Exp / Math.Log are IEEE-correctly-rounded by
// .NET 7+ on supported platforms; sediment evaluation is stable).
//
// Append-only Merkle chain: every new stratum's PrevHash = previous
// stratum's StratumHash on the same anchor. Tampering any prior stratum
// breaks the verify chain. Signer = MemSedStratumSigner with charter RSA.

namespace SharedLibrary.Intelligence.MemSed.V1;

public enum StratumKind
{
    Memory = 1,
    Trauma = 2,
    Mythic = 3,
}

public sealed record MemSedStratum(
    string      AnchorId,
    long        LogicalTimestamp,
    StratumKind Kind,
    int         KindOrdinal,
    double      Deposit,
    double      DecayCoefficient,
    double      AmplifyCoefficient,
    string      PrevHashBlake2b,
    string      StratumHashBlake2b,
    string      SignatureHex)
{
    public const string SchemaTag         = "cinema.metaphysics.memsed.stratum.v1";
    public const double DepositMin        = 0.0;
    public const double DepositMax        = 1.0;
    public const double DecayMin          = 0.0;
    public const double DecayMax          = 1.0;
    public const double AmplifyMin        = 0.0;
    public const double AmplifyMax        = 1.0;
    public const double TraumaFloor       = 0.05;
    public const string GenesisPrevMarker = "";
}

public sealed record MemSedSummary(
    string AnchorId,
    long   QueryTimestamp,
    int    StratumCount,
    double MemoryInfluence,
    double TraumaInfluence,
    double MythicInfluence,
    double TotalInfluence)
{
    public const string SchemaTag = "cinema.metaphysics.memsed.summary.v1";
}
