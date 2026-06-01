// Bharat Cinema OS · N32 Wave N32.1 — Universal Cinema-OS Pilot-Story Registry substrate.
//
// Sealed record carrying the full role-binding set for ONE pilot story cell
// (e.g. the T7 cell). The manifest itself is pilot-agnostic — it just holds
// opaque PilotStoryId + a list of role bindings, plus the canonical hash
// and RSA signature. Concrete instances (with their concrete literals) live
// under the story-namespace exemption path; kernel consumers receive only
// the verified IReadOnlyDictionary<roleKey, CharacterId/AssetKindTag> view.
//
// Schema tag    = "cinema.pilot-story.binding-manifest.v1"
// Reason-trace Ns = "cinema.pilot-story.binding-manifest"

namespace SharedLibrary.Intelligence.PilotStory.V1;

using System.Collections.Generic;

public sealed record PilotStoryBindingManifest(
    string                                Schema,
    string                                PilotStoryId,
    int                                   BindingCount,
    IReadOnlyList<PilotStoryRoleBinding>  Bindings,
    string                                ManifestHashBlake2b,
    string                                SignatureHex)
{
    public const string SchemaTag = "cinema.pilot-story.binding-manifest.v1";
}
