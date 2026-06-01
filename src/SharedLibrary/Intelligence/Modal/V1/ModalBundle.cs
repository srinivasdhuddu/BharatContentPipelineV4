// Bharat Cinema OS · E23 — Multi-Modal Output.
// Same story-seed compiles to mp4 + comic-strip + podcast + novella,
// all sharing the same lineage hash.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Modal.V1;

public enum ModalKind
{
    Mp4 = 0,
    ComicStrip = 1,
    Podcast = 2,
    Novella = 3,
}

public sealed record ModalOutputReceipt(
    string Schema,
    string StorySeedHashBlake2b,
    ModalKind Modality,
    string ModalitySchemaTag,
    string PayloadHashBlake2b,
    string LineageHashBlake2b,
    string OutputHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.modal.output.v1";
}

public sealed record ModalBundleReceipt(
    string Schema,
    string StorySeedHashBlake2b,
    ImmutableArray<ModalOutputReceipt> Outputs,
    string LineageMerkleHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.modal.bundle.v1";
}
