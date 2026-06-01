// Bharat Master P0e — Pillar Field · FieldAxis sealed enum.
//
// Per Cinema OS Vision doc §3 (CINEMA_OS_BROTHER_VISION_2026.md) +
// brother's research docs 4, 6, 7: the world contains an emotional
// field with 8 distinct channels that modulate light, music, pacing,
// framing. This enum is the typed axis surface for the field solver.
//
// IMPORTANT (charter rule #12 truthful verdict): this is a SEPARATE
// axis space from CinemaOS.Eci.EmotionAxis (the 8-rasa convention
// used by EnvironmentReactionResolver). The rasa axis describes a
// scene's classical mood; FieldAxis describes per-cell propagated
// emotional pressure. They are related but not the same — the rasa
// axis is a categorical label, the field axis is a continuous
// scalar per cell.
//
// Axis order is STABLE — solver Lerp tables and canonical-JSON byte
// layout depend on it. Never reorder.

namespace CinemaOS.Field;

public enum FieldAxis
{
    /// <summary>Fear — destabilising apprehension; tightens framing, lowers tempo.</summary>
    Fear = 0,

    /// <summary>Hope — forward pull; widens harmony, lifts brightness.</summary>
    Hope = 1,

    /// <summary>Tension — unresolved pressure; compresses pacing, raises drone.</summary>
    Tension = 2,

    /// <summary>Grief — heavy stillness; slows motion, drops air movement.</summary>
    Grief = 3,

    /// <summary>Wonder — outward expansion; widens lenses, lifts choir.</summary>
    Wonder = 4,

    /// <summary>Joy — light, kinetic; sparkle particles, melodic widening.</summary>
    Joy = 5,

    /// <summary>Anger — confrontational heat; shake rises, brass enters.</summary>
    Anger = 6,

    /// <summary>Calm — baseline equilibrium; dawn-river default.</summary>
    Calm = 7,
}
