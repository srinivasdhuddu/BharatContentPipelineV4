// Bharat Cinema OS · E20.G2 — License link primitive.

namespace SharedLibrary.Intelligence.CanonGate.V1.License;

public sealed record LicenseLink(
    string Schema,
    string AssetId,
    string IssuerTag,
    string ParentLicenseHashBlake2b,
    string LicenseHashBlake2b,
    string LinkHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.gate.canon.license.v1";
}
