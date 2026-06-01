// Bharat Cinema OS - PAE - QuadrupedMammalProportions.
//
// Deterministic proportion record for the quadruped-mammal archetype
// (lion / cow / horse / dog class). Same LCG ±5% pattern as
// HumanoidProportionsKernel so byte-identical replay holds across
// machines.
//
// All measurements in Blender world units (meters). Defaults
// reflect a medium-large mammal reference (e.g. adult lion / large
// dog scale: ~1.6m nose-to-tail body, ~1.0m shoulder height).
//
// Reason-trace Ns = "rcos.pae.quadruped".

namespace SharedLibrary.Intelligence.Pae.V1;

using System.Globalization;

public sealed record QuadrupedMammalProportions(
    double BodyLengthMeters,
    double ShoulderHeightMeters,
    double ChestWidthMeters,
    double FrontLegLengthMeters,
    double BackLegLengthMeters,
    double NeckLengthMeters,
    double HeadLengthMeters,
    double HeadWidthMeters,
    double TailLengthMeters)
{
    public const string Ns = "rcos.pae.quadruped";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"bodyLM\":" + BodyLengthMeters.ToString("R", inv) + ","
            + "\"shoulderHM\":" + ShoulderHeightMeters.ToString("R", inv) + ","
            + "\"chestWM\":" + ChestWidthMeters.ToString("R", inv) + ","
            + "\"frontLegLM\":" + FrontLegLengthMeters.ToString("R", inv) + ","
            + "\"backLegLM\":" + BackLegLengthMeters.ToString("R", inv) + ","
            + "\"neckLM\":" + NeckLengthMeters.ToString("R", inv) + ","
            + "\"headLM\":" + HeadLengthMeters.ToString("R", inv) + ","
            + "\"headWM\":" + HeadWidthMeters.ToString("R", inv) + ","
            + "\"tailLM\":" + TailLengthMeters.ToString("R", inv)
            + "}";
    }
}

public static class QuadrupedMammalProportionsKernel
{
    private const string Ns = "rcos.pae.quadruped";

    public static QuadrupedMammalProportions Derive(long seed)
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

            return new QuadrupedMammalProportions(
                BodyLengthMeters:     Px(1.60),
                ShoulderHeightMeters: Px(1.00),
                ChestWidthMeters:     Px(0.42),
                FrontLegLengthMeters: Px(0.90),
                BackLegLengthMeters:  Px(0.95),
                NeckLengthMeters:     Px(0.34),
                HeadLengthMeters:     Px(0.30),
                HeadWidthMeters:      Px(0.22),
                TailLengthMeters:     Px(0.75));
        }
    }
}
