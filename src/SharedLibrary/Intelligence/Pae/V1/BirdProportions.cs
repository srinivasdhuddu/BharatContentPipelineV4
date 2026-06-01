// Bharat Cinema OS - PAE - BirdProportions.
//
// Deterministic proportion record for the bird archetype
// (parrot / owl / dove / eagle class). Same LCG ±5% pattern.
//
// Meters. Defaults: medium bird (~0.35 m body, ~1.1 m wingspan).
//
// Reason-trace Ns = "rcos.pae.bird".

namespace SharedLibrary.Intelligence.Pae.V1;

using System.Globalization;

public sealed record BirdProportions(
    double BodyLengthMeters,
    double BodyDiameterMeters,
    double WingSpanMeters,
    double WingChordMeters,
    double NeckLengthMeters,
    double HeadDiameterMeters,
    double BeakLengthMeters,
    double LegLengthMeters,
    double TailLengthMeters)
{
    public const string Ns = "rcos.pae.bird";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"bodyLM\":" + BodyLengthMeters.ToString("R", inv) + ","
            + "\"bodyDM\":" + BodyDiameterMeters.ToString("R", inv) + ","
            + "\"wingSpanM\":" + WingSpanMeters.ToString("R", inv) + ","
            + "\"wingChordM\":" + WingChordMeters.ToString("R", inv) + ","
            + "\"neckLM\":" + NeckLengthMeters.ToString("R", inv) + ","
            + "\"headDM\":" + HeadDiameterMeters.ToString("R", inv) + ","
            + "\"beakLM\":" + BeakLengthMeters.ToString("R", inv) + ","
            + "\"legLM\":" + LegLengthMeters.ToString("R", inv) + ","
            + "\"tailLM\":" + TailLengthMeters.ToString("R", inv)
            + "}";
    }
}

public static class BirdProportionsKernel
{
    private const string Ns = "rcos.pae.bird";

    public static BirdProportions Derive(long seed)
    {
        unchecked
        {
            uint state = (uint)((ulong)seed * 2654435761UL);
            double Next()
            {
                state = (uint)(1664525u * state + 1013904223u);
                double t = state / 4294967296.0;
                return (t - 0.5) * 0.1;
            }
            double Px(double baseM) => baseM * (1.0 + Next());

            return new BirdProportions(
                BodyLengthMeters:   Px(0.35),
                BodyDiameterMeters: Px(0.14),
                WingSpanMeters:     Px(1.10),
                WingChordMeters:    Px(0.22),
                NeckLengthMeters:   Px(0.08),
                HeadDiameterMeters: Px(0.09),
                BeakLengthMeters:   Px(0.05),
                LegLengthMeters:    Px(0.16),
                TailLengthMeters:   Px(0.18));
        }
    }
}
