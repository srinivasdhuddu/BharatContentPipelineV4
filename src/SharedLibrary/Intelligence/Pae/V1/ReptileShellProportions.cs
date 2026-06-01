// Bharat Cinema OS - PAE - ReptileShellProportions.
//
// Deterministic proportion record for the reptile-shell archetype
// (turtle / tortoise class). Same LCG ±5% pattern.
//
// All meters. Defaults reflect a medium tortoise (~0.4 m shell).
//
// Reason-trace Ns = "rcos.pae.reptile".

namespace SharedLibrary.Intelligence.Pae.V1;

using System.Globalization;

public sealed record ReptileShellProportions(
    double ShellLengthMeters,
    double ShellWidthMeters,
    double ShellHeightMeters,
    double LegLengthMeters,
    double NeckLengthMeters,
    double HeadLengthMeters,
    double HeadWidthMeters,
    double TailLengthMeters)
{
    public const string Ns = "rcos.pae.reptile";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"shellLM\":" + ShellLengthMeters.ToString("R", inv) + ","
            + "\"shellWM\":" + ShellWidthMeters.ToString("R", inv) + ","
            + "\"shellHM\":" + ShellHeightMeters.ToString("R", inv) + ","
            + "\"legLM\":" + LegLengthMeters.ToString("R", inv) + ","
            + "\"neckLM\":" + NeckLengthMeters.ToString("R", inv) + ","
            + "\"headLM\":" + HeadLengthMeters.ToString("R", inv) + ","
            + "\"headWM\":" + HeadWidthMeters.ToString("R", inv) + ","
            + "\"tailLM\":" + TailLengthMeters.ToString("R", inv)
            + "}";
    }
}

public static class ReptileShellProportionsKernel
{
    private const string Ns = "rcos.pae.reptile";

    public static ReptileShellProportions Derive(long seed)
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

            return new ReptileShellProportions(
                ShellLengthMeters: Px(0.40),
                ShellWidthMeters:  Px(0.30),
                ShellHeightMeters: Px(0.18),
                LegLengthMeters:   Px(0.12),
                NeckLengthMeters:  Px(0.10),
                HeadLengthMeters:  Px(0.09),
                HeadWidthMeters:   Px(0.07),
                TailLengthMeters:  Px(0.08));
        }
    }
}
