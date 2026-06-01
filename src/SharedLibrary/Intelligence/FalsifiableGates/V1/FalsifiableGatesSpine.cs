// Bharat Cinema OS · Tier 2.12 · FalsifiableGatesSpine.
//
// Signed manifest of all falsifying gates declared in AIM §18 spine
// families G6/G7/G8. Family counts pinned: G6=16, G7=8, G8=12, total
// 36. Sealed primary-ctor only.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.FalsifiableGates.V1;

public sealed record FalsifiableGatesSpine(
    string Schema,
    IReadOnlyList<FalsifiableGateDescriptor> Descriptors,
    int G6Count,
    int G7Count,
    int G8Count,
    int TotalCount,
    string DescriptorListHashBlake2b,
    string SpineHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.falsifiable.spine.v1";

    public const int LockedG6Count = 16;
    public const int LockedG7Count = 8;
    public const int LockedG8Count = 12;
    public const int LockedTotal   = LockedG6Count + LockedG7Count + LockedG8Count;
}
