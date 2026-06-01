// Bharat Cinema OS · E7.M3 — Procedural stem renderer: PCM buffer.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Music.V1.Stem;

/// <summary>
/// 16-bit PCM mono buffer for a single canonical stem.
/// </summary>
public sealed record StemBuffer(
    string StemTag,
    int SampleRateHz,
    int Channels,
    ImmutableArray<short> Samples16);
