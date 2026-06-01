// Bharat Cinema OS · Tier 4.5 · CharacterKit Assembly substrate.
//
// Charter (AIM ch.13 §4): a CharacterKit binds Identity across all 17
// nativity lanes. IdentityHash is byte-invariant across overlays — only
// the cultural Overlay differs per language/nativity. Falsifies PCDU
// Claim #11 ("same lead character in every lane").
//
// IdentityHash composition (sorted, canonical):
//     blake2b-256( rigHash | meshHash | blendshapeHash | voiceDnaHash
//                  | sorted permitted verbs joined by ';' )
// Overlays are SIGNED as part of KitHash, but DO NOT enter IdentityHash.
//
// Charter Ns:
//   cinema.character.kit.assembler
//   cinema.character.kit.signer
//
// Brutal-honesty gap: upstream stream-03 (Rig), stream-06 (VoiceDna)
// and ARKit-52 BlendshapeSet sources are not yet wired; this substrate
// accepts opaque hex hashes as proxies. Upstream wiring is additive
// per Law 15.

namespace SharedLibrary.Intelligence.CharacterKit.V1;

public sealed record CharacterKit(
    string                                        Schema,
    string                                        CharacterId,
    string                                        RigHashHex,
    string                                        MeshHashHex,
    string                                        BlendshapeSetHashHex,
    string                                        VoiceDnaHashHex,
    System.Collections.Generic.IReadOnlyList<string>                                          PermittedVerbs,
    System.Collections.Generic.IReadOnlyDictionary<SharedLibrary.Intelligence.Taxonomy.V1.LanguageNativityLane, string> Overlays,
    string                                        IdentityHashBlake2bHex,
    string                                        KitHashBlake2bHex,
    string                                        SignatureHex)
{
    public const string SchemaTag       = "cinema.character.kit.v1";
    public const int    HashHexBytes    = 64;   // Blake2b-256 = 32 bytes = 64 hex chars
    public const int    MinPermittedVerbs = 1;
}
