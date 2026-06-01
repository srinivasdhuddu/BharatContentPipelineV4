// Bharat Cinema OS - Epic L4 - IdentityContinuityReceipt.
//
// Signed per-beat snapshot of a character's three-axis identity:
//   - IdentityHash         (stable from CharacterIdentityRegistry)
//   - VoiceDnaHashBlake2b  (derived from id + nativity)
//   - AppearanceVectorHashBlake2b (Blake2b over the 8-D Features)
//
// Two receipts in the same (T7, N1, F1) cell are "continuous" iff
// all three hashes match AND the character id matches; the witness
// primitive `IdentityContinuityWitness.Witness(a, b)` proves it.
//
// Reason-trace Ns = "cinema.identity.continuity" (on the witness).

namespace SharedLibrary.Intelligence.Continuity.V1;

public sealed record IdentityContinuityReceipt(
    string Schema,
    string BeatId,
    string CharacterId,
    string StoryAxisTag,
    string NativityAxisTag,
    string Archetype,
    string Outfit,
    string IdentityHash,
    string VoiceDnaHashBlake2b,
    string AppearanceVectorHashBlake2b,
    string ContinuityHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.identity.continuity.v1";
}
