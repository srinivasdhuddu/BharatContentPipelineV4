// Bharat Cinema OS · Tier 9.2 · ACPBR Lighting Directive record.
// Per-beat 3-point lighting parameters (KEY/FILL/RIM) derived from the
// signed render-instruction packet. Matches the locked Blender hero-shot
// 3-point pattern (SUN+SUN+AREA back-top), tinted by physics warmth and
// modulated by chaos jitter.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrLightChannel(
    string Role,             // "key" | "fill" | "rim"
    double Strength,         // SUN strength (key/fill) or AREA wattage scale (rim)
    double Red, double Green, double Blue,
    double SizeScale);        // RIM only meaningful; KEY/FILL = 1.0

public sealed record AcpbrLightingDirective(
    long                            BeatId,
    IReadOnlyList<AcpbrLightChannel> Channels,    // exactly 3: key, fill, rim
    double                           ColorTempBias); // [-1,1] negative=cool, positive=warm

public sealed record AcpbrLightingDirectivePacket(
    string                                  Schema,
    string                                  MovieId,
    long                                    BeatCount,
    IReadOnlyList<AcpbrLightingDirective>   Directives,
    IReadOnlyList<string>                   ReasonTrace,
    string                                  SourceRenderPacketHashHex,
    string                                  PacketHashBlake2bHex,
    string                                  SignatureHex)
{
    public const string SchemaTag              = "cinema.acpbr.lighting.directive.v1";
    public const int    HashHexBytes           = 64;
    public const int    MinReasonTraceCount    = 4;
    public const int    ChannelCount           = 3;
    public static readonly IReadOnlyList<string> CanonicalRoles = new[] { "key", "fill", "rim" };

    // Locked baseline (matches user-memory hero-shot pattern):
    //   KEY  SUN warm (1.0, 0.92, 0.78) strength 4.0
    //   FILL SUN cool (0.78, 0.86, 1.0) strength 1.5
    //   RIM  AREA back-top (1.0, 0.85, 0.7) strength 8000 W, sizeScale 1.2
    public const double KeyBaseStrength  = 4.0;
    public const double FillBaseStrength = 1.5;
    public const double RimBaseStrength  = 8000.0;
    public const double RimBaseSize      = 1.2;
}
