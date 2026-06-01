namespace SharedLibrary.Narrative.State;

/// <summary>
/// BNOS Layer 4 — per-character runtime state.
///
/// Characters in BNOS are state machines, not text fields. This record is the
/// instantaneous slice; the VM keeps a per-character history so downstream
/// systems (Performance Engine, Cinematic IDE) can ask "what was this character's
/// stress at second 1240?" deterministically.
/// </summary>
/// <param name="Id">Stable character id (e.g. "<char-slug>", "fisherman").</param>
/// <param name="Emotion">Dominant emotion label at this slice.</param>
/// <param name="Energy">Drive level [0,1] — how much the character is actively pushing the story.</param>
/// <param name="Stress">Cumulative pressure [0,1] — feeds emotion transitions (Stress &gt; 0.8 ⇒ desperation).</param>
public sealed record CharacterState(
    string Id,
    string Emotion,
    double Energy,
    double Stress)
{
    /// <summary>Resting / calm starting state for a freshly-introduced character.</summary>
    public static CharacterState Resting(string id) =>
        new(Id: id, Emotion: "calm", Energy: 0.5, Stress: 0.0);

    /// <summary>Stress threshold above which the agent flips emotion to "desperation" by default.</summary>
    public const double DesperationThreshold = 0.8;
}
