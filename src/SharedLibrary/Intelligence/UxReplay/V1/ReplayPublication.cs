// Bharat Cinema OS · E31 — Replay Theatre Public Surface.
// Public URL → receipt → reproduce byte-equivalent output.
// Charter §9 promise made public.

namespace SharedLibrary.Intelligence.UxReplay.V1;

public sealed record ReplayPublication(
    string Schema,
    string PublicUrl,
    string ReceiptHashBlake2b,
    string OriginalOutputHashBlake2b,
    string ReproducedOutputHashBlake2b,
    bool ReproductionPasses,
    long PublishedAtMicros,
    string PublicationHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ux.replay.publication.v1";
}
