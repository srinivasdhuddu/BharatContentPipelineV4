// Bharat Cinema OS · N4 sub-step N4.1 · CulturalFidelityLicense.
//
// Per-nativity-lane cultural-fidelity licence cap (basis points).
// One license per lane bounds how much cultural-fidelity the
// system is allowed to spend in plans tagged for that lane.
// AIM §7 "Privacy-budgeted nativity adaptation".
//
// Schema tag: cinema.nativity.license.v1
// Ns:         cinema.nativity.license

namespace SharedLibrary.Intelligence.Nativity.V1.Budget;

public sealed record CulturalFidelityLicense(
    string Schema,
    string NativityLaneTag,
    int    LicensedFidelityBp,
    string LicenseHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.nativity.license.v1";
}
