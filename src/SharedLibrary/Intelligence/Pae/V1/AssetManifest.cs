// Bharat Cinema OS - ProceduralAssetEngine - Signed asset manifest.
//
// The output side of §3.1: a deterministic, signed manifest that
// binds (1) the originating AssetRequest hash, (2) the emitted
// Python script hash (Blake2b-256 of the bpy text), (3) the
// shape-key catalog schema, and (4) the .blend path hint where
// the runner will land the file when it executes the script.
//
// The manifest itself is signed independently of the script.
// AssetCache (§3.4) will key on RequestHashBlake2b. Director's
// JourneyRuntimeHost will accept a manifest only if Verify=true
// AND its RequestHashBlake2b matches the one it minted.
//
// Reason-trace Ns = "rcos.pae.manifest".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record AssetManifest(
    string RequestHashBlake2b,
    ArchetypeKind Archetype,
    string Role,
    string BlendPathHint,
    string EmittedScriptHashBlake2b,
    string ScriptSchema,
    string ShapeKeyCatalogSchema,
    int VisemeChannelCount,
    int EmotionChannelCount,
    string CreatedUtcIso,
    string ManifestHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.pae.manifest.v1";
}
