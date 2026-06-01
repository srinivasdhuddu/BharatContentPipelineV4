// Bharat Cinema OS · Tier 9.3 · ACPBR World Fog Directive record.
// Per-beat volumetric atmosphere derived from physics field.
// Inverse-sanctity → density rises (terror/fog), high-sanctity → near zero.
// Reuses the locked density vocabulary from cinema-os memory:
//   0.0015 = atmospheric haze, 0.005 = soft fog, 0.02 = full occlusion.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrWorldFogDirective(
    long   BeatId,
    double Density,           // [0, 0.025]
    double Red, double Green, double Blue,
    string Mode);             // "off" | "haze" | "soft" | "heavy"

public sealed record AcpbrWorldFogDirectivePacket(
    string                                  Schema,
    string                                  MovieId,
    long                                    BeatCount,
    IReadOnlyList<AcpbrWorldFogDirective>   Directives,
    IReadOnlyList<string>                   ReasonTrace,
    string                                  SourceRenderPacketHashHex,
    string                                  PacketHashBlake2bHex,
    string                                  SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.world.fog.v1";
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 4;

    public const double DensityMin   = 0.0;
    public const double DensityMax   = 0.025;
    public const double ModeHazeMin  = 0.001;
    public const double ModeSoftMin  = 0.004;
    public const double ModeHeavyMin = 0.015;

    public static string ModeFor(double density) => density switch
    {
        < ModeHazeMin  => "off",
        < ModeSoftMin  => "haze",
        < ModeHeavyMin => "soft",
        _              => "heavy",
    };
}
