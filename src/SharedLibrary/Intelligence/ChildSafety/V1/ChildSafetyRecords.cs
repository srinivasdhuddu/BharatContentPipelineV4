// Bharat Cinema OS · Tier 4.6 · Child-Replacement / Child-Safety substrate.
//
// New Law-20 lock (declared here, additive per Law 15):
//   "Any character whose IsMinor flag is true MUST resolve to an
//    in-house synthetic asset registered with status=Locked. Real-
//    child likenesses MUST NOT enter the render pipeline."
//
// Substrate v1:
//   ChildSafetyStatus (Created→Reviewed→Approved→Locked one-way).
//   ChildSafetyRecord — signed binding between CharacterKit identity
//     hash and approved synthetic asset hash.
//   ChildSafetyRegistry — Merkle-rooted append-only collection.
//   ChildSafetyEnforcer.EnforceBeforeRender — pure-static gate the
//     A-tier render leg MUST call before submitting any kit.
//
// Zero ambiguity: fail-closed on minors.
//
// Charter Ns:
//   cinema.safety.child.record
//   cinema.safety.child.registry
//   cinema.safety.child.enforcer

namespace SharedLibrary.Intelligence.ChildSafety.V1;

public enum ChildSafetyStatus
{
    Created  = 1,
    Reviewed = 2,
    Approved = 3,
    Locked   = 4,
}

public sealed record ChildSafetyRecord(
    string             Schema,
    string             CharacterId,
    bool               IsMinor,
    string             IdentityHashBlake2bHex,
    string             SyntheticAssetHashBlake2bHex,
    ChildSafetyStatus  Status,
    int                StatusOrdinal,
    string             ContentIdBlake2bHex,
    string             RecordHashBlake2bHex,
    string             SignatureHex)
{
    public const string SchemaTag    = "cinema.safety.child.record.v1";
    public const int    HashHexBytes = 64;
}

public sealed record ChildSafetyRegistry(
    string                                           Schema,
    System.Collections.Generic.IReadOnlyList<ChildSafetyRecord> Records,
    string                                           MerkleRootBlake2bHex,
    string                                           SignatureHex)
{
    public const string SchemaTag = "cinema.safety.child.registry.v1";
}
