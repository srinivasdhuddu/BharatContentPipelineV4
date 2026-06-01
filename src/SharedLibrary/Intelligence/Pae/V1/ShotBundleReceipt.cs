// Bharat Cinema OS - PAE - ShotBundleReceipt.
//
// A signed, top-level receipt that closes the §3 graph for one
// shot by cross-binding three already-signed receipts:
//   * one signed SceneSpec     (rcos.scene.spec.v1)      — §3.3
//   * one signed MaterialBinding (rcos.mat.binding.v1)   — §3.2
//   * one or more signed AssetManifests (rcos.pae.manifest.v1) — §3.1
//
// The bundle does NOT replace any of those receipts. It is a
// thin, deterministic attestation that the three layers refer
// to each other consistently: the scene references the binding
// by hash; the binding references the focal character asset by
// request hash; and every character placement in the scene is
// backed by a verified manifest.
//
// Reason-trace Ns = "rcos.shot".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record ShotBundleReceipt(
    string Schema,
    string JobId,
    string ShotId,
    string PlanHashBlake2b,
    string SceneHashBlake2b,
    string MaterialBindingHashBlake2b,
    string FocalAssetRequestHashBlake2b,
    int ManifestCount,
    int CharacterCount,
    bool Pass,
    string Reason,
    string CreatedUtcIso,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.shot.bundle.v1";
}
