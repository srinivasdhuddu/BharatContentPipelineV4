// Bharat Cinema OS - Phase D6 - Geometry-Nodes ecosystem patch
// signed receipt.
//
// Sealed record carrying the locked ecosystem-patch specification
// produced by EcosystemPatchSpecAssembler. The receipt cryptographically
// pins:
//
//   - Kind             (Forest | Water | Fire | Cloth)
//   - AreaWidthMeters  / AreaDepthMeters
//   - DensityPerSqMeter
//   - Seed
//   - ItemCount        ( = max(1, round(W * D * density)) )
//   - SpecHashBlake2b  (over canonical receipt minus hash+sig)
//   - SignatureHex     (RSA over the SpecHashBlake2b mod n)
//
// The receipt is the upstream input to EcosystemGeometryNodesEmitter
// (the bpy script writer). The signature verifies under the charter
// triple (D=2753, E=17, N=3233) for fixtures.
//
// Schema tag = "rcos.pae.gn.ecosystem.v1".
// Reason-trace Ns = "rcos.pae.gn.ecosystem".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record EcosystemPatchSpec(
    string Schema,
    string Kind,
    double AreaWidthMeters,
    double AreaDepthMeters,
    double DensityPerSqMeter,
    long   Seed,
    int    ItemCount,
    string SpecHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.pae.gn.ecosystem.v1";
}
