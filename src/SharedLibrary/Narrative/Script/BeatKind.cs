namespace SharedLibrary.Narrative.Script;

/// <summary>
/// BNOS Layer 5 — kind of a <see cref="Beat"/>.
/// Drives the deterministic Beat → Shot rule engine in Commit 4.
/// </summary>
/// <remarks>
/// Source: "Cinematic OS Development.docx" §10.1 — Atomic Script IR units.
/// </remarks>
public enum BeatKind
{
    /// <summary>Pure visual moment, no dialogue. The wide shot, the establishing landscape, the still face.</summary>
    Visual = 0,

    /// <summary>A line spoken by exactly one character. Carries text, emotion, and target audience.</summary>
    Dialogue = 1,

    /// <summary>A character action — running, drawing a sword, picking up a phone. No dialogue but choreographed.</summary>
    Action = 2,

    /// <summary>A scene/place transition — fade, cut, time-skip, location-skip. Zero characters typically present.</summary>
    Transition = 3,

    /// <summary>An establishing shot at the start of a scene — sets place, time, mood, before any dialogue/action.</summary>
    Establishing = 4,
}
