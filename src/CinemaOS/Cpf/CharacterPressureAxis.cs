// Bharat Master P0i — Pillar CPF · CharacterPressureAxis sealed enum.
//
// Per CINEMA_OS_BROTHER_VISION_2026.md §1 "Character as Emotional
// Pressure Field" (doc 7) + §4 row P0i: characters are not
// role+dialogue, they are an 8-channel internal pressure field
// `(Desire, Fear, Anger, Grief, Hope, Resolve, Doubt, Loyalty)`.
// Scenes emerge from differences between these pressures across
// characters, weighted by their relationship topology — not from
// hand-authored screenplay beats.
//
// IMPORTANT (charter rule #12 truthful verdict): this axis space is
// DISTINCT from CinemaOS.Field.FieldAxis. The Field axis describes
// per-cell propagated world emotion; the CPF axis describes per
// character internal pressure. They are sibling axes, not the same
// space. Downstream phases (P0k) may correlate them, but they are
// never identified.
//
// Axis order is STABLE — solver canonical-JSON byte layout depends
// on it. Never reorder.

namespace CinemaOS.Cpf;

public enum CharacterPressureAxis
{
    /// <summary>Desire — pull toward an unmet goal.</summary>
    Desire = 0,

    /// <summary>Fear — pull away from a perceived threat.</summary>
    Fear = 1,

    /// <summary>Anger — outward confrontational pressure.</summary>
    Anger = 2,

    /// <summary>Grief — inward heavy stillness from loss.</summary>
    Grief = 3,

    /// <summary>Hope — forward orientation toward possibility.</summary>
    Hope = 4,

    /// <summary>Resolve — committed will to act despite cost.</summary>
    Resolve = 5,

    /// <summary>Doubt — uncertainty about own action.</summary>
    Doubt = 6,

    /// <summary>Loyalty — bond pressure toward another character.</summary>
    Loyalty = 7,
}
