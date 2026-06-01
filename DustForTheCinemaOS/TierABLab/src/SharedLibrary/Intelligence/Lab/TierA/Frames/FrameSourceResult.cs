// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) — sealed
// primary-ctor record describing the output of an IFrameSource.
//
// Charter rule #6 (sealed records, primary-ctor only). Pure data.
//
// ContentHashHex is the Blake2b-256 hex of the raw pixel byte stream
// (NOT the file bytes — the file may include format headers and
// host-line-ending quirks). This keeps the hash host-independent and
// fold-able into producer manifests so a tampered frame breaks the
// downstream slice hash.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Lab.TierA.Frames;

/// <summary>
/// Deterministic, immutable description of one frame-source emission.
/// </summary>
public sealed record FrameSourceResult(
    ImmutableArray<string> FramePaths,
    string ContentHashHex,
    string Reason);
