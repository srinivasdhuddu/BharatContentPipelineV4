// Bharat Cinema OS · E7.M4 — Mixed PCM output buffer.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Music.V1.Mix;

public sealed record MixedBuffer(
    int SampleRateHz,
    int Channels,
    ImmutableArray<short> Samples16);
