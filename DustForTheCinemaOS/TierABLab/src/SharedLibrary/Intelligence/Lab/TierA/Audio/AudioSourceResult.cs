// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) — sealed
// primary-ctor record describing the output of an IAudioSource.
//
// Charter rule #6 (sealed records, primary-ctor only).
//
// ContentHashHex is the Blake2b-256 hex of the raw PCM byte stream
// (NOT the file bytes — the file has a WAV header). This keeps the
// hash independent of header layout and host-line-ending quirks.

namespace SharedLibrary.Intelligence.Lab.TierA.Audio;

/// <summary>
/// Deterministic, immutable description of one audio-source emission.
/// </summary>
public sealed record AudioSourceResult(
    string FilePath,
    int DurationMs,
    string ContentHashHex,
    string Reason);
