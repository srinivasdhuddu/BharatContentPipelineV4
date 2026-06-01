// Bharat Cinema OS · Tier 2.14 · LivedState observer-core record.
//
// 7-dimensional observer-core per AIM §10 (Innovations Beyond Research)
// and §20 (Computational Metaphysics Lock Plan). Every kernel produces
// one LivedState per frame; CCL Felt-Fidelity axis consumes the
// trajectory. Each scalar bounded to [0,1]. Sealed primary-ctor only.

using System;

namespace SharedLibrary.Intelligence.Observer.V1;

public sealed record LivedState(
    double Anticipation,
    double EmotionalInertia,
    double SymbolicSaturation,
    double MemoryActivation,
    double IdentityResonance,
    double ExistentialTension,
    double TranscendenceThreshold)
{
    public const string SchemaTag    = "cinema.observer.lived-state.v1";
    public const int    ChannelCount = 7;
    public const double ChannelMin   = 0.0;
    public const double ChannelMax   = 1.0;

    public double[] AsArray() => new[]
    {
        Anticipation,
        EmotionalInertia,
        SymbolicSaturation,
        MemoryActivation,
        IdentityResonance,
        ExistentialTension,
        TranscendenceThreshold,
    };

    public static LivedState FromArray(double[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length != ChannelCount)
            throw new InvalidOperationException($"cinema.observer.lived-state|channel-count|{values.Length}");
        return new LivedState(
            values[0], values[1], values[2], values[3],
            values[4], values[5], values[6]);
    }

    public bool InRange()
    {
        foreach (var v in AsArray())
            if (v < ChannelMin || v > ChannelMax) return false;
        return true;
    }
}
