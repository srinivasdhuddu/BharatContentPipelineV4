// Bharat Cinema OS · Tier 2.19 · AssetManifest provenance record.
//
// Additive lineage layer for `Pae/V1/AssetManifest`. The V1 manifest
// itself is left untouched (Law 15 — no deletion of brother's prior
// work); this provenance record binds 6 lineage fields by referencing
// the V1 manifest's RequestHashBlake2b. Cid = Blake2b-256(modelHash
// || seedHex || promptHash || parentRequestHash) → deterministic
// cache key. Sealed primary-ctor only.

namespace SharedLibrary.Intelligence.Pae.V1.Provenance;

public sealed record AssetManifestProvenance(
    string  Schema,
    string  RequestHashBlake2b,
    string  GenerationModelIdBlake2b,
    string  GenerationSeedHex,
    string  PromptCanonicalHashBlake2b,
    string  ParentAssetRequestHashBlake2b,
    string  ContentIdBlake2b,
    int     NativityLaneOrdinal,
    string  ProvenanceHashBlake2b,
    string  SignatureHex)
{
    public const string SchemaTag           = "cinema.pae.manifest.provenance.v1";
    public const int    NativityLaneMin     = 1;
    public const int    NativityLaneMax     = 17;
    public const string GenesisParentMarker = "";
}
