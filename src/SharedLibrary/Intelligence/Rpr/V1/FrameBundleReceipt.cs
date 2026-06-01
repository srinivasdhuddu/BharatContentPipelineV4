// Bharat Cinema OS - Epic I2 - signed FrameBundleReceipt.
// Holds the merkle hash of real frame bytes produced by the
// EEVEE-Next runner (or by the deterministic-stub backend used
// in charter tests). Source-script-hash binds the bundle to the
// I1 bpy script that produced it.

namespace SharedLibrary.Intelligence.Rpr.V1;

public sealed record FrameBundleReceipt(
    string Schema,
    string BeatId,
    string EmbodimentId,
    string BackendKind,
    int FrameCount,
    string FrameBytesMerkleHashBlake2b,
    string SourceScriptHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rpr.framebundle.v1";

    /// <summary>Real Blender 5.1 EEVEE-Next render.</summary>
    public const string BackendEeveeNext = "eevee-next";

    /// <summary>
    /// Deterministic in-process stub used by the charter suite
    /// (no Blender binary). Frame bytes are caller-supplied and
    /// merkled exactly the same way as real frames. Test-only;
    /// the gated live runner only ever emits <see cref="BackendEeveeNext"/>.
    /// </summary>
    public const string BackendDeterministicStub = "deterministic-stub";
}
