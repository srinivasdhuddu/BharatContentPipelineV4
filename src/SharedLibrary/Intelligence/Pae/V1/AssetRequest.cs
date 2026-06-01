// Bharat Cinema OS - ProceduralAssetEngine - Signed asset request.
//
// The named, signed, surface-API entry point promised in
// src/MyBrotherMemory/13_PROCEDURAL_ASSET_NOTE.md §3.1:
//
//   "Inputs (signed AssetRequest):
//     (archetypeId, nativityCode, styleHash, seed, role)."
//
// This is the seam the Director calls when it needs an asset.
// The engine returns a deterministic Python script + signed
// AssetManifest. No human-Blender-artist on the team; Real
// Cinema OS is the artist.
//
// Reason-trace Ns = "rcos.pae.request".

namespace SharedLibrary.Intelligence.Pae.V1;

/// <summary>
/// Signed request to the ProceduralAssetEngine. Bound to a JobId,
/// a UTC timestamp and a deterministic seed. Carries a Blake2b
/// lineage hash + RSA signature mirroring the CinemaOsRequest /
/// EnsEmotionalTensor signer pattern.
/// </summary>
public sealed record AssetRequest(
    string JobId,
    ArchetypeKind Archetype,
    string Role,
    string NativityCode,
    string StyleHash,
    long Seed,
    string UtcIso,
    string RequestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.pae.request.v1";
}
