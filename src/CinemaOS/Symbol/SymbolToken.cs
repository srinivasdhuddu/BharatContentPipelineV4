// Bharat Master P0f — Pillar Symbol · SymbolToken sealed enum.
//
// Per CINEMA_OS_BROTHER_VISION_2026.md §1 layer 4 + §3 Add-on E,
// and brother's research doc 4: cinematic symbols carry pre-shared
// meaning that the Observer camera and Music Brain consume. This
// enum is the typed, ownership-stable token surface.
//
// Honest scope (charter rule #12): this is a SMALL seed lexicon
// chosen from brother's docs (rain, mirror, fog, corridor, sunset,
// dust, threshold, empty-chair). Project-extensible via additional
// tables is in scope LATER (P0i+ when characters arrive); P0f
// freezes the seven seed tokens + None so downstream solvers can
// reason on a stable enum.
//
// Order is STABLE. Canonical-JSON layout depends on it. Never
// reorder.

namespace CinemaOS.Symbol;

public enum SymbolToken
{
    /// <summary>No symbol attached to this cell.</summary>
    None = 0,

    /// <summary>Rain — loss / cleansing.</summary>
    Rain = 1,

    /// <summary>Mirror — identity / self-confrontation.</summary>
    Mirror = 2,

    /// <summary>Fog — uncertainty / cognitive obscurity.</summary>
    Fog = 3,

    /// <summary>Narrow corridor — emotional pressure / inevitability.</summary>
    Corridor = 4,

    /// <summary>Sunset — endings / passage of time.</summary>
    Sunset = 5,

    /// <summary>Dust — decay / forgotten memory.</summary>
    Dust = 6,

    /// <summary>Threshold (doorway) — transition / decision point.</summary>
    Threshold = 7,

    /// <summary>Empty chair — absence / unresolved presence.</summary>
    EmptyChair = 8,
}
