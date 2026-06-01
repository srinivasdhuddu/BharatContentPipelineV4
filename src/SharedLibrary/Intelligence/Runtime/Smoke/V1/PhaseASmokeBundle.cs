// Phase A end-to-end smoke — sealed signed bundle.
//
// Binds Phase A1 (frames) + A2 (motion) + A3 (speech) + A4 (mux) + A5
// (asset library) into a single signed record that proves all five legs
// were exercised in one run with cross-references intact.
//
// Schema tag: cinema.rcos.runtime.smoke.v1
// Ns:         cinema.rcos.runtime.smoke

namespace SharedLibrary.Intelligence.Runtime.Smoke.V1;

public sealed record PhaseASmokeBundle(
    string Schema,
    string JobId,
    string ProducedAtUtcIso,

    // A5 — asset library
    string AssetLibraryManifestHash,
    string AssetLibraryMerkleRoot,
    int AssetLibraryAssetCount,

    // A3 — speech
    string SpeechClipHash,
    string SpeechAudioBytesHash,
    int SpeechSampleCount,
    int SpeechSampleRateHz,

    // A2 — motion (lipsync action clip)
    string LipSyncClipHash,
    int LipSyncFrameCount,

    // A1 — frames
    string FramesMerkleRootBlake2b,
    int FrameCount,
    int FramesPerSecond,
    int FrameWidth,
    int FrameHeight,
    int DurationSeconds,

    // A4 — video
    string VideoArtifactHash,
    string VideoContainerHash,
    long  VideoContainerByteLength,
    string VideoStatus,

    // Bundle
    string SeedHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rcos.runtime.smoke.v1";
}
