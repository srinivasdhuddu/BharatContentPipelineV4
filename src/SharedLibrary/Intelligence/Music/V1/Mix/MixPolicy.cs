// Bharat Cinema OS · E7.M4 — Adaptive mixer: mix policy.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Music.V1.Mix;

/// <summary>
/// Per-stem gain on a <see cref="MixPolicy"/>, expressed in dB.
/// Linear-gain factor = 10^(<see cref="GainDb"/> / 20).
/// </summary>
public sealed record StemGain(string StemTag, double GainDb);

/// <summary>
/// Signed mix policy: per-stem gains (in dB) plus a master gain.
/// Pure data — no EQ, no compression, no reverb.
/// </summary>
public sealed record MixPolicy(
    string Schema,
    ImmutableArray<StemGain> StemGains,
    double MasterGainDb,
    string PolicyHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.music.mix.policy.v1";
}
