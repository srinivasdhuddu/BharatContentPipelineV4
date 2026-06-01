// Bharat Cinema OS · Tier 2.12 · FalsifiableGateDescriptor.
//
// One falsifying-gate entry per epic / engine / PCDU claim, mapping
// to AIM §18 spine families G6 (per-epic derivation), G7 (Scene
// Invention Layer engines), G8 (PCDU 12-claim ledger). Sealed
// primary-ctor only.

namespace SharedLibrary.Intelligence.FalsifiableGates.V1;

public sealed record FalsifiableGateDescriptor(
    string Family,
    string Code,
    string FalsifyingReasonTag)
{
    public const string SchemaTag = "cinema.falsifiable.gate-descriptor.v1";

    public const string FamilyG6 = "G6";
    public const string FamilyG7 = "G7";
    public const string FamilyG8 = "G8";
}
