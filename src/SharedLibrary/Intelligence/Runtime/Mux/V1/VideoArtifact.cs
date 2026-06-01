// Phase A4 (REAL_CINEMA_OS_LOCK_PLAN) — VideoArtifact schema.
//
// A VideoArtifact is the signed deterministic record of one muxed MP4
// (or its honest placeholder). We do NOT inline the MP4 bytes inside
// the signed record — they live beside the JSON as artifact.mp4 and
// only their Blake2b-256 hash + byte length appear in the signature.
//
// Determinism contract:
//   - FrameCount, FramesPerSecond, FrameWidth/Height, SampleRateHz,
//     SampleCount, AudioByteLength all int / long.
//   - FrameHashesBlake2b: one entry per frame, in frame order.
//   - No float anywhere in a signed field.
//
// Ns: cinema.rcos.runtime.mux

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Runtime.Mux.V1;

public enum VideoArtifactStatus
{
    MuxedByRealFfmpeg,
    FfmpegNotAvailableDeterministicPlaceholder,
}

public sealed record VideoArtifact(
    string Schema,
    string JobId,
    string ClipId,
    int FrameCount,
    int FramesPerSecond,
    int FrameWidth,
    int FrameHeight,
    int SampleRateHz,
    int Channels,
    int SampleCount,
    ImmutableArray<string> FrameHashesBlake2b,
    string AudioBytesHashBlake2b,
    long AudioByteLength,
    string ContainerBytesHashBlake2b,
    long ContainerByteLength,
    string FfmpegVersionLine,
    VideoArtifactStatus Status,
    string ProducedAtUtcIso,
    string SeedHashBlake2b,
    string ArtifactHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rcos.runtime.mux.video.v1";
    public int DurationMillis =>
        FramesPerSecond <= 0 ? 0 : (FrameCount * 1000) / FramesPerSecond;
}
