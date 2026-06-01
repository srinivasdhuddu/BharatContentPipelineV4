// Bharat Cinema OS - Epic L4 - IdentityContinuityWitnessReceipt.
//
// Signed receipt over a pair of IdentityContinuityReceipts in the
// same (Story, Nativity) cell. Pass when all three identity axes
// match across the two beats; reject with named axis on first
// mismatch.
//
// Reason-trace Ns = "cinema.identity.continuity" (on the witness).

namespace SharedLibrary.Intelligence.Continuity.V1;

public sealed record IdentityContinuityWitnessReceipt(
    string Schema,
    string CharacterId,
    string StoryAxisTag,
    string NativityAxisTag,
    string BeatIdA,
    string BeatIdB,
    string SourceReceiptAHashBlake2b,
    string SourceReceiptBHashBlake2b,
    bool Pass,
    string FailedAxis,
    string Reason,
    string WitnessHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.identity.continuity.witness.v1";

    public const string AxisNone = "none";
    public const string AxisCharacterId = "character-id";
    public const string AxisIdentityHash = "identity-hash";
    public const string AxisVoiceDna = "voice-dna";
    public const string AxisAppearance = "appearance-vector";
    public const string AxisStoryTag = "story-axis-tag";
    public const string AxisNativityTag = "nativity-axis-tag";
}
