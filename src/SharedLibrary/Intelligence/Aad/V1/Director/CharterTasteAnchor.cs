// Bharat Cinema OS · N5 sub-step N5.1 · CharterTasteAnchor.
//
// Signed locked-Charter aesthetic anchor consumed by the
// Autonomous Artistic Director (AAD). AIM §14.
//
// The body itself is treated as an opaque JSON blob; only its
// canonical hash + signature matter at the contract layer.
//
// Schema tag: cinema.aad.anchor.v1
// Ns:         cinema.aad.anchor

namespace SharedLibrary.Intelligence.Aad.V1.Director;

public sealed record CharterTasteAnchor(
    string Schema,
    string AnchorBodyJson,
    string AnchorHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.aad.anchor.v1";
}
