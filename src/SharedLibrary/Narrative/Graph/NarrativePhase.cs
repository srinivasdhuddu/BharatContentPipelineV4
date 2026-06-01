namespace SharedLibrary.Narrative.Graph;

/// <summary>
/// BNOS Layer 1 — story-phase classification of a <see cref="NarrativeNode"/>.
/// Drives the <c>EnergyTransitionRules</c> (Tension / Conflict deltas).
/// Orthogonal to <see cref="NodeType"/>: the graph topology can be
/// <c>Parallel</c> while the story phase is <c>Conflict</c>.
/// </summary>
/// <remarks>
/// Source: "Cinematic OS Development.docx" §6 — Temporal Spine segments.
/// </remarks>
public enum NarrativePhase
{
    /// <summary>The 0–120s grabber. Must spike Tension above the room's resting level fast.</summary>
    Hook = 0,

    /// <summary>Calm exposition. World, character, stakes introduced.</summary>
    Setup = 1,

    /// <summary>Pressure builds. Tension trends up, no resolution yet.</summary>
    RisingConflict = 2,

    /// <summary>The active fight. Highest dialogue pressure window.</summary>
    Conflict = 3,

    /// <summary>The peak. Tension at its maximum; story decides itself here.</summary>
    Peak = 4,

    /// <summary>The release. Tension trends down. Audience exhales.</summary>
    Resolution = 5,
}
