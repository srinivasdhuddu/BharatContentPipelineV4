// Bharat Cinema OS · Tier 8.3 · ACPBR (E50) Physics-Beyond-Realism Field record.
// Per-beat cinematic-physics modulators derived from the audience-consciousness tensor.
// Fields modulate gravity bend, time dilation, mass-emotion coupling, light sanctity,
// space curvature, and chaos/order balance — letting world physics respond to
// audience consciousness state. Bound to a signed AcpbrAudienceConsciousnessTensor.

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record AcpbrPhysicsField(string Name, double Value);

public sealed record AcpbrPhysicsBeyondRealismField(
    string                       Schema,
    string                       MovieId,
    long                         BeatId,
    IReadOnlyList<AcpbrPhysicsField> Fields,
    IReadOnlyList<string>        ReasonTrace,
    string                       SourceConsciousnessHashHex,
    string                       FieldHashBlake2bHex,
    string                       SignatureHex)
{
    public const string SchemaTag           = "cinema.acpbr.physics.v1";
    public const int    FieldCount          = 6;
    public const int    HashHexBytes        = 64;
    public const int    MinReasonTraceCount = 5;

    // Locked canonical order. Each field has its own declared range.
    public static readonly IReadOnlyList<string> CanonicalFieldNames = new[]
    {
        "gravity-bend",        // [0, 1]      0 = none, 1 = max bend toward focal point
        "time-dilation",       // [0.25, 4.0] 1 = normal, >1 slow-mo, <1 fast-fwd
        "mass-emotion-coupling", // [0, 1]    0 = newtonian, 1 = fully emotion-driven
        "light-sanctity",      // [0, 1]      0 = profane, 1 = devotional bloom
        "space-curvature",     // [-1, 1]     -1 = closed/dark, +1 = open/warm
        "chaos-order-balance", // [0, 1]      0 = order, 1 = chaos
    };

    public static (double lo, double hi) RangeOf(string name) => name switch
    {
        "time-dilation"  => (0.25, 4.0),
        "space-curvature"=> (-1.0, 1.0),
        _                => (0.0, 1.0),
    };
}
