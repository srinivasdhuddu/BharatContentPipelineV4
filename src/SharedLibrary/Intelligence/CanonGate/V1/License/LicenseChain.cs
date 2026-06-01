// Bharat Cinema OS · E20.G2 — License chain aggregate.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.CanonGate.V1.License;

public sealed record LicenseChain(
    string Schema,
    string AssetId,
    ImmutableArray<LicenseLink> Links,
    string ChainHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.gate.canon.licensechain.v1";
}
