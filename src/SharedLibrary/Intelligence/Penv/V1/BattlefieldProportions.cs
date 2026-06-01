// Bharat Cinema OS - Phase E2 - Battlefield proportions.
//
// Deterministic per-seed environment proportions for the
// OpenBattlefield archetype (battlefield-plains). All meters.
//
// Reason-trace Ns = "rcos.penv.battlefield".

namespace SharedLibrary.Intelligence.Penv.V1;

using System.Globalization;

public sealed record BattlefieldProportions(
    double GroundRadiusMeters,   // half-side of the ground square
    double HorizonRingRadius,    // distance to hill ring
    double HorizonRingHeight,    // peak height of hill ring
    int    HillSegments,         // 8..24
    double SkyDomeRadius,
    int    DustClumpCount,       // scattered dust mound count
    double DustClumpRadiusBase)  // base radius before perturbation
{
    public const string Ns = "rcos.penv.battlefield";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"groundRM\":"      + GroundRadiusMeters.ToString("R", inv) + ","
            + "\"horizonRM\":"     + HorizonRingRadius.ToString("R", inv) + ","
            + "\"horizonHM\":"     + HorizonRingHeight.ToString("R", inv) + ","
            + "\"hillSegments\":"  + HillSegments.ToString(inv) + ","
            + "\"skyRM\":"         + SkyDomeRadius.ToString("R", inv) + ","
            + "\"dustCount\":"     + DustClumpCount.ToString(inv) + ","
            + "\"dustRBaseM\":"    + DustClumpRadiusBase.ToString("R", inv)
            + "}";
    }
}

public static class BattlefieldProportionsKernel
{
    public const string Ns = "rcos.penv.battlefield";

    public static BattlefieldProportions Derive(long seed)
    {
        unchecked
        {
            uint state = (uint)((ulong)seed * 2654435761UL + 0x9E3779B9u);
            double Next()
            {
                state = (uint)(1664525u * state + 1013904223u);
                double t = state / 4294967296.0;
                return (t - 0.5) * 0.1; // ±0.05
            }
            int NextInt(int lo, int hi)
            {
                state = (uint)(1664525u * state + 1013904223u);
                return (int)(lo + (state % (uint)(hi - lo + 1)));
            }

            return new BattlefieldProportions(
                GroundRadiusMeters: 80.0 * (1.0 + Next()),
                HorizonRingRadius:  120.0 * (1.0 + Next()),
                HorizonRingHeight:  18.0 * (1.0 + Next()),
                HillSegments:       NextInt(12, 20),
                SkyDomeRadius:      180.0 * (1.0 + Next()),
                DustClumpCount:     NextInt(18, 32),
                DustClumpRadiusBase: 2.4 * (1.0 + Next()));
        }
    }
}
