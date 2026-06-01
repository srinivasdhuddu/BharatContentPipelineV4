// Bharat Cinema OS - Phase E3 - BeatTensor.
//
// Procedural performance intent. Drives walk cycle phase + camera
// grammar selection. Pure value type, canonical JSON.
//
// Reason-trace Ns = "rcos.pperf.beat".

namespace SharedLibrary.Intelligence.Pperf.V1;

using System.Globalization;

public enum BeatIntent
{
    StandWitness = 1,  // locked wide static, actor static
    WalkToward   = 2,  // dolly tracking, actor walks +Y
    FightStance  = 3,  // low orbit, actor planted
}

public sealed record BeatTensor(
    BeatIntent Intent,
    double Intensity,   // 0..1
    double Phase)       // 0..1 location in story arc
{
    public const string Ns = "rcos.pperf.beat";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"intent\":\"" + Intent + "\","
            + "\"intensity\":" + Intensity.ToString("R", inv) + ","
            + "\"phase\":" + Phase.ToString("R", inv)
            + "}";
    }
}
