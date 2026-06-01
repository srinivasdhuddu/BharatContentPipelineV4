// Bharat Cinema OS · Tier 5.7 · BRF Phase 31 — Interspace Resonance &
// Geodesic Bridges. Lokas do not exist as isolated islands. Brother's
// rule: when scenes cross between lokas, the bleed of light-temperature,
// reverb tail, costume colour, and motif fragment must be *deterministic*
// and traceable. Audience preference \u2265 70% even when <20% can name
// the reason.

namespace SharedLibrary.Intelligence.Brf.V1;

/// <summary>
/// The four cross-loka bleed channels. Each channel is a single scalar
/// in [0,1] indicating how much of the source loka leaks into the
/// target loka at the resonance link.
/// </summary>
public enum BleedChannel
{
    LightTemperatureGhost = 1,
    ReverbTailEcho        = 2,
    SharedCostumeColor    = 3,
    MotifFragment         = 4,
}

public sealed record BleedAmplitudes(
    double LightTemperatureGhost,
    double ReverbTailEcho,
    double SharedCostumeColor,
    double MotifFragment)
{
    public const double Min = 0.0;
    public const double Max = 1.0;
}

public sealed record BrfResonanceLink(
    string                                  Schema,
    LokaAnchorId                            SourceAnchor,
    LokaAnchorId                            TargetAnchor,
    BleedAmplitudes                         Amplitudes,
    double                                  LinkStrength,   // geometric mean of the 4 channels, [0,1]
    System.Collections.Generic.IReadOnlyList<string> ReasonTrace,
    string                                  LinkHashBlake2bHex,
    string                                  SignatureHex)
{
    public const string SchemaTag           = "cinema.world.brf.resonance.link.v1";
    public const int    BleedChannelCount   = 4;
    public const int    MinReasonTraceCount = 4;
    public const int    HashHexBytes        = 64;
}

public sealed record GeodesicHop(LokaAnchorId From, LokaAnchorId To, double LinkStrength);

public sealed record BrfGeodesicPath(
    string                                              Schema,
    LokaAnchorId                                        Origin,
    LokaAnchorId                                        Destination,
    System.Collections.Generic.IReadOnlyList<GeodesicHop> Hops,
    double                                              PathStrength,   // product of hop strengths
    System.Collections.Generic.IReadOnlyList<string>    ReasonTrace,
    string                                              PathHashBlake2bHex,
    string                                              SignatureHex)
{
    public const string SchemaTag           = "cinema.world.brf.resonance.path.v1";
    public const int    MaxHops             = 6;
    public const int    MinReasonTraceCount = 3;
}
