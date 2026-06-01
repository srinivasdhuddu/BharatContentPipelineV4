namespace SharedLibrary.Narrative.Conversation;

/// <summary>
/// BNOS Layer 7 — atomic spoken/silent turn in a conversation.
///
/// A <c>DialogueTurn</c> is the row of the Conversation IR. Pure data; no behaviour.
/// Each turn is anchored to a <see cref="Script.Beat"/> by id, but the conversation
/// runtime owns its scheduling — beats are wall-clock authoritative for a SCENE,
/// turns are wall-clock authoritative for a CONVERSATION inside the scene.
/// </summary>
/// <param name="Id">Stable id (e.g. "turn_0", "turn_arjun_a"). Unique within a graph.</param>
/// <param name="BeatId">FK back to the parent Beat.</param>
/// <param name="SpeakerCharacterId">Stable character id; same speaker can never have two overlapping turns.</param>
/// <param name="Text">Spoken text (may be empty for silent reactions).</param>
/// <param name="Emotion">Lower-cased emotion label.</param>
/// <param name="EmotionIntensity">[0, 1] — drives collision resolution (higher wins).</param>
/// <param name="DurationSeconds">Wall-clock duration. Must be &gt; 0.</param>
public sealed record DialogueTurn(
    string Id,
    string BeatId,
    string SpeakerCharacterId,
    string Text,
    string Emotion,
    double EmotionIntensity,
    int DurationSeconds);
