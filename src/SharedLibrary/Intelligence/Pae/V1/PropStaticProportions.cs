// Bharat Cinema OS - PAE - PropStaticProportions.
//
// Deterministic proportion record for the prop-static archetype
// (vase / sword / scroll / lantern class). Same LCG ±5% pattern.
//
// PropStatic intentionally has NO armature and NO shape-keys.
// It is static set-dressing; expressivity is delegated to style
// + material packets, not rigging.
//
// Three independent axes (X, Y, Z extent) so the archetype can
// span a tall vase, a long sword, or a flat scroll without
// further sub-typing — the StyleProfile + material decide which.
//
// Meters. Defaults: ~0.3 m cube reference.
//
// Reason-trace Ns = "rcos.pae.prop".

namespace SharedLibrary.Intelligence.Pae.V1;

using System.Globalization;

public sealed record PropStaticProportions(
    double WidthMeters,
    double DepthMeters,
    double HeightMeters,
    double BevelMeters)
{
    public const string Ns = "rcos.pae.prop";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"widthM\":" + WidthMeters.ToString("R", inv) + ","
            + "\"depthM\":" + DepthMeters.ToString("R", inv) + ","
            + "\"heightM\":" + HeightMeters.ToString("R", inv) + ","
            + "\"bevelM\":" + BevelMeters.ToString("R", inv)
            + "}";
    }
}

public static class PropStaticProportionsKernel
{
    private const string Ns = "rcos.pae.prop";

    public static PropStaticProportions Derive(long seed)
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

            return new PropStaticProportions(
                WidthMeters:  Px(0.30),
                DepthMeters:  Px(0.30),
                HeightMeters: Px(0.30),
                BevelMeters:  Px(0.015));
        }
    }
}
