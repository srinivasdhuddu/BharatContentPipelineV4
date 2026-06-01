// Bharat Cinema OS - Phase E1.1 - HumanoidProportions.
//
// Deterministic proportion record for the humanoid archetype.
// Pure-static derivation from (seed, archetype) — the same seed
// always yields the same proportions on every machine. This is
// the mathematical anchor for claim #2 of the Provability Ledger
// (procedural humanoid byte-identical replay).
//
// All measurements are in Blender world units (meters). Defaults
// reflect a 1.78m adult male reference; seed perturbs ±5%.
//
// Reason-trace Ns = "rcos.pae.humanoid".

namespace SharedLibrary.Intelligence.Pae.V1;

using System.Globalization;

public sealed record HumanoidProportions(
    double HeightMeters,
    double ShoulderWidthMeters,
    double HipWidthMeters,
    double ArmLengthMeters,
    double LegLengthMeters,
    double TorsoLengthMeters,
    double NeckLengthMeters,
    double HeadHeightMeters,
    double HeadWidthMeters)
{
    public const string Ns = "rcos.pae.humanoid";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"heightM\":" + HeightMeters.ToString("R", inv) + ","
            + "\"shoulderWM\":" + ShoulderWidthMeters.ToString("R", inv) + ","
            + "\"hipWM\":" + HipWidthMeters.ToString("R", inv) + ","
            + "\"armLM\":" + ArmLengthMeters.ToString("R", inv) + ","
            + "\"legLM\":" + LegLengthMeters.ToString("R", inv) + ","
            + "\"torsoLM\":" + TorsoLengthMeters.ToString("R", inv) + ","
            + "\"neckLM\":" + NeckLengthMeters.ToString("R", inv) + ","
            + "\"headHM\":" + HeadHeightMeters.ToString("R", inv) + ","
            + "\"headWM\":" + HeadWidthMeters.ToString("R", inv)
            + "}";
    }
}

public static class HumanoidProportionsKernel
{
    private const string Ns = "rcos.pae.humanoid";

    /// <summary>
    /// Pure deterministic derivation. Uses a small fixed LCG keyed
    /// on the seed for a ±5% per-axis perturbation. No external
    /// dependencies; identical across machines (no platform RNG).
    /// </summary>
    public static HumanoidProportions Derive(long seed)
    {
        // LCG (Numerical Recipes): xn+1 = (a*xn + c) mod m.
        // a = 1664525, c = 1013904223, m = 2^32.
        unchecked
        {
            uint state = (uint)((ulong)seed * 2654435761UL); // splitmix-style init
            double Next() // returns in (-0.05, +0.05)
            {
                state = (uint)(1664525u * state + 1013904223u);
                double t = state / 4294967296.0;     // [0, 1)
                return (t - 0.5) * 0.1;              // ±0.05
            }

            double Px(double baseM) => baseM * (1.0 + Next());

            return new HumanoidProportions(
                HeightMeters:         Px(1.78),
                ShoulderWidthMeters:  Px(0.46),
                HipWidthMeters:       Px(0.36),
                ArmLengthMeters:      Px(0.74),
                LegLengthMeters:      Px(0.92),
                TorsoLengthMeters:    Px(0.56),
                NeckLengthMeters:     Px(0.12),
                HeadHeightMeters:     Px(0.23),
                HeadWidthMeters:      Px(0.17));
        }
    }
}
